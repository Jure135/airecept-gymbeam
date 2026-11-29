using System.Text;
using System.Text.Json.Nodes;
using AiRecept.Core;

namespace AiRecept.Llm;

/// <summary>
/// Single entry point for every model call. Responsibilities:
/// 1. writes an auditable request (llm/NAME.request.json + .request.md) – these are the "prompts used";
/// 2. caches answers by request hash (resume after interruption, no double spending, identical re-runs);
/// 3. validates the answer against the JSON schema (and lets the API model fix itself once);
/// 4. records tokens / timings in run.json (generation time is kept separate from work time).
/// </summary>
public sealed class LlmGateway
{
    private readonly RunContext _ctx;
    private readonly ILlmProvider _provider;

    public LlmGateway(RunContext ctx, ILlmProvider provider)
    {
        _ctx = ctx;
        _provider = provider;
    }

    public string ProviderName => _provider.Name;
    public string Model => _provider.Model;

    /// <summary>Wall-clock milliseconds spent waiting for the model during the current process.</summary>
    public long WaitMs { get; private set; }

    public async Task<T> CompleteAsync<T>(LlmRequest req, CancellationToken ct = default)
    {
        req = NormalizeNewlines(req);
        var hash = RequestHash(req);
        var dir = _ctx.LlmDir;
        var reqJsonPath = Path.Combine(dir, req.Name + ".request.json");
        var reqMdPath = Path.Combine(dir, req.Name + ".request.md");
        var respPath = Path.Combine(dir, req.Name + ".response.json");
        var metaPath = Path.Combine(dir, req.Name + ".meta.json");

        var previous = Json.TryLoad<RequestFile>(reqJsonPath);
        if (previous?.RequestHash != hash)
        {
            if (File.Exists(respPath))
            {
                var stale = Path.Combine(dir, $"{req.Name}.stale-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.Move(respPath, stale);
                _ctx.Log.Warn($"Zahtjev '{req.Name}' se promijenio – stari odgovor arhiviran kao {Path.GetFileName(stale)}.");
            }
            if (File.Exists(metaPath)) File.Delete(metaPath);
            WriteRequestFiles(req, hash, reqJsonPath, reqMdPath, respPath);
        }

        // 1) Answer already on disk (cache / resume / agent answer)?
        if (File.Exists(respPath))
        {
            var meta = Json.TryLoad<ResponseMeta>(metaPath);
            if (meta is null || meta.RequestHash == hash)
            {
                var json = Json.ExtractJsonObject(Files.ReadText(respPath));
                var errors = SchemaGenerator.Validate(Json.ParseNode(json), req.Schema);
                if (errors.Count == 0)
                {
                    if (meta is null)
                    {
                        var issued = FindRecord(req.Name)?.IssuedAt ?? File.GetCreationTime(reqJsonPath);
                        var answeredAt = File.GetLastWriteTime(respPath);
                        var waited = (long)Math.Max(0, (answeredAt - issued.LocalDateTime).TotalMilliseconds);
                        meta = new ResponseMeta
                        {
                            RequestHash = hash,
                            Provider = _provider.Name,
                            Model = _provider.Model,
                            CompletedAt = DateTimeOffset.Now,
                            DurationMs = waited,
                        };
                        Json.Save(metaPath, meta);
                        Record(req, hash, "ok", new LlmUsage(), waited);
                        _ctx.Log.Ok($"LLM '{req.Name}': odgovor agenta prihvaćen ({meta.Model}).");
                    }
                    else
                    {
                        Record(req, hash, "cached", new LlmUsage(), 0, keepExisting: true);
                        _ctx.Log.Info($"LLM '{req.Name}': korišten spremljeni odgovor (hash {Hashing.Short(hash)}).");
                    }
                    PrettyRewrite(respPath, json);
                    return Json.Deserialize<T>(json);
                }

                if (_provider.Name == "agent")
                {
                    throw new InvalidOperationException(
                        $"Odgovor u {Path.GetFileName(respPath)} ne odgovara JSON shemi:\n - " + string.Join("\n - ", errors.Take(25)) +
                        "\nIspravite datoteku i ponovno pokrenite.");
                }
                _ctx.Log.Warn($"Spremljeni odgovor '{req.Name}' nije valjan ({errors.Count} grešaka) – ponovno generiram.");
                File.Delete(respPath);
            }
        }

        // 2) Ask the provider.
        _ctx.Log.Step($"LLM '{req.Name}' → {_provider.Name} ({_provider.Model}) …");
        var issuedAt = DateTimeOffset.Now;
        LlmResult result;
        try
        {
            result = await _provider.CompleteAsync(req, hash, ct);
        }
        catch (AgentResponsePendingException)
        {
            Record(req, hash, "pending", new LlmUsage(), 0, issuedAt: issuedAt);
            _ctx.SaveState();
            throw;
        }

        var text = result.Json;
        var validation = SchemaGenerator.Validate(Json.ParseNode(text), req.Schema);
        long totalMs = result.DurationMs;
        var usage = result.Usage;
        if (validation.Count > 0 && _provider.Name != "agent")
        {
            _ctx.Log.Warn($"Odgovor ne odgovara shemi ({validation.Count}) – tražim ispravak od modela.");
            var retry = new LlmRequest
            {
                Name = req.Name,
                Phase = req.Phase,
                System = req.System,
                Context = req.Context,
                Images = req.Images,
                Schema = req.Schema,
                MaxTokens = req.MaxTokens,
                Task = req.Task + "\n\nPREVIOUS ANSWER WAS INVALID. Fix these schema errors and answer again with the full JSON:\n - " +
                       string.Join("\n - ", validation.Take(25)),
            };
            var second = await _provider.CompleteAsync(retry, hash, ct);
            text = second.Json;
            totalMs += second.DurationMs;
            usage = Sum(usage, second.Usage);
            validation = SchemaGenerator.Validate(Json.ParseNode(text), req.Schema);
            if (validation.Count > 0)
                throw new InvalidOperationException($"Model nije vratio valjan JSON za '{req.Name}':\n - " + string.Join("\n - ", validation.Take(15)));
        }

        PrettyRewrite(respPath, text);
        Json.Save(metaPath, new ResponseMeta
        {
            RequestHash = hash,
            Provider = result.Provider,
            Model = result.Model,
            CompletedAt = DateTimeOffset.Now,
            DurationMs = totalMs,
            InputTokens = usage.InputTokens,
            OutputTokens = usage.OutputTokens,
            CacheReadTokens = usage.CacheReadTokens,
            CacheCreationTokens = usage.CacheCreationTokens,
        });
        WaitMs += totalMs;
        Record(req, hash, "ok", usage, totalMs, issuedAt: issuedAt);
        _ctx.Log.Ok($"LLM '{req.Name}' gotov za {totalMs / 1000.0:0.0} s (in {usage.InputTokens}, out {usage.OutputTokens}, cache read {usage.CacheReadTokens}).");
        return Json.Deserialize<T>(text);
    }

    /// <summary>
    /// CRLF → LF everywhere. Prompt text comes from files and C# raw strings whose line endings depend on the
    /// checkout (git autocrlf on Windows vs Linux/macOS); without this the request hash – and therefore the
    /// cache/resume of every saved answer – would change from machine to machine.
    /// </summary>
    public static LlmRequest NormalizeNewlines(LlmRequest r) => new()
    {
        Name = r.Name,
        Phase = r.Phase,
        System = r.System.Replace("\r\n", "\n"),
        Context = r.Context.Replace("\r\n", "\n"),
        Task = r.Task.Replace("\r\n", "\n"),
        Images = r.Images,
        Schema = r.Schema,
        MaxTokens = r.MaxTokens,
    };

    public static string RequestHash(LlmRequest req)
    {
        var sb = new StringBuilder();
        sb.Append(req.System).Append('␞').Append(req.Context).Append('␞').Append(req.Task).Append('␞');
        sb.Append(req.Schema.ToJsonString());
        foreach (var img in req.Images)
            sb.Append('␞').Append(img.Label).Append(':').Append(File.Exists(img.Path) ? Hashing.Sha256File(img.Path) : "missing");
        return Hashing.Sha256(sb.ToString());
    }

    private void WriteRequestFiles(LlmRequest req, string hash, string jsonPath, string mdPath, string respPath)
    {
        var file = new RequestFile
        {
            Name = req.Name,
            Phase = req.Phase,
            RequestHash = hash,
            CreatedAt = DateTimeOffset.Now,
            System = req.System,
            Context = req.Context,
            Task = req.Task,
            Images = req.Images.Select(i => new RequestImage { Label = i.Label, Path = _ctx.Rel(i.Path) }).ToList(),
            Schema = req.Schema.DeepClone().AsObject(),
        };
        Json.Save(jsonPath, file);

        var md = new StringBuilder();
        md.AppendLine($"# LLM zahtjev: `{req.Name}` (faza: {req.Phase})");
        md.AppendLine();
        md.AppendLine($"- Hash zahtjeva: `{Hashing.Short(hash)}`");
        md.AppendLine($"- Očekivani odgovor: **samo JSON objekt** prema shemi na dnu, spremljen u `{_ctx.Rel(respPath)}`");
        md.AppendLine("- Agent: pročitajte cijeli zahtjev, otvorite priložene slike (putanje su relativne na mapu izvođenja), zatim zapišite JSON odgovor. Ne mijenjajte druge datoteke.");
        md.AppendLine();
        md.AppendLine("## System prompt");
        md.AppendLine();
        md.AppendLine(req.System);
        md.AppendLine();
        if (!string.IsNullOrWhiteSpace(req.Context))
        {
            md.AppendLine("## Kontekst (zajednički, cache)");
            md.AppendLine();
            md.AppendLine(req.Context);
            md.AppendLine();
        }
        if (req.Images.Count > 0)
        {
            md.AppendLine("## Priložene slike");
            md.AppendLine();
            for (var i = 0; i < req.Images.Count; i++)
                md.AppendLine($"{i + 1}. {req.Images[i].Label} — `{_ctx.Rel(req.Images[i].Path)}`");
            md.AppendLine();
        }
        md.AppendLine("## Zadatak");
        md.AppendLine();
        md.AppendLine(req.Task);
        md.AppendLine();
        md.AppendLine("## JSON shema odgovora");
        md.AppendLine();
        md.AppendLine("```json");
        md.AppendLine(req.Schema.ToJsonString(Json.Options));
        md.AppendLine("```");
        Files.WriteAtomic(mdPath, md.ToString());
    }

    private static void PrettyRewrite(string path, string json)
    {
        var node = Json.ParseNode(json);
        Files.WriteAtomic(path, Json.Readable(node is null ? json : node.ToJsonString(Json.Options)));
    }

    private LlmCallRecord? FindRecord(string name) => _ctx.State.LlmCalls.LastOrDefault(c => c.Name == name);

    private void Record(LlmRequest req, string hash, string status, LlmUsage usage, long ms,
        DateTimeOffset? issuedAt = null, bool keepExisting = false)
    {
        var existing = FindRecord(req.Name);
        if (keepExisting && existing is not null && existing.RequestHash == hash) return;
        if (existing is null || existing.RequestHash != hash || existing.Status is "ok" or "failed")
        {
            if (existing is not null && existing.RequestHash == hash && existing.Status == "ok" && status == "cached") return;
            // an older request with the same name (different hash) is superseded – keep it for audit, hide it in reports
            foreach (var old in _ctx.State.LlmCalls.Where(c => c.Name == req.Name && c.RequestHash != hash))
                old.Status = "superseded";
            existing = new LlmCallRecord { Name = req.Name, Phase = req.Phase, RequestHash = hash, IssuedAt = issuedAt ?? DateTimeOffset.Now };
            _ctx.State.LlmCalls.Add(existing);
        }
        existing.Provider = _provider.Name;
        existing.Model = _provider.Model;
        existing.Status = status;
        existing.InputTokens = usage.InputTokens;
        existing.OutputTokens = usage.OutputTokens;
        existing.CacheReadTokens = usage.CacheReadTokens;
        existing.CacheCreationTokens = usage.CacheCreationTokens;
        existing.DurationMs = ms;
        if (status is "ok" or "cached") existing.CompletedAt = DateTimeOffset.Now;
        _ctx.SaveState();
    }

    private static LlmUsage Sum(LlmUsage a, LlmUsage b) => new()
    {
        InputTokens = a.InputTokens + b.InputTokens,
        OutputTokens = a.OutputTokens + b.OutputTokens,
        CacheReadTokens = a.CacheReadTokens + b.CacheReadTokens,
        CacheCreationTokens = a.CacheCreationTokens + b.CacheCreationTokens,
    };

    private sealed class RequestFile
    {
        public string Name { get; set; } = "";
        public string Phase { get; set; } = "";
        public string RequestHash { get; set; } = "";
        public DateTimeOffset CreatedAt { get; set; }
        public string System { get; set; } = "";
        public string Context { get; set; } = "";
        public string Task { get; set; } = "";
        public List<RequestImage> Images { get; set; } = new();
        public JsonObject Schema { get; set; } = new();
    }

    private sealed class RequestImage
    {
        public string Label { get; set; } = "";
        public string Path { get; set; } = "";
    }

    private sealed class ResponseMeta
    {
        public string RequestHash { get; set; } = "";
        public string Provider { get; set; } = "";
        public string Model { get; set; } = "";
        public DateTimeOffset CompletedAt { get; set; }
        public long DurationMs { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long CacheReadTokens { get; set; }
        public long CacheCreationTokens { get; set; }
    }
}
