using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AiRecept.Config;
using AiRecept.Rendering;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace AiRecept.Llm;

/// <summary>
/// Claude Messages API via the official Anthropic C# SDK.
/// - structured outputs (output_config.format = JSON schema generated from our C# models)
/// - vision (product contact sheets, rendered slides for QA)
/// - prompt caching (system prompt + shared run context are cache breakpoints)
/// - adaptive thinking (always on for Claude Opus 5.5) with explicit effort
/// - server-side refusal fallback (beta) as recommended for Claude Opus 5.5
/// - streaming, so long outputs never hit HTTP timeouts
/// </summary>
public sealed class AnthropicProvider : ILlmProvider
{
    private readonly LlmConfig _cfg;
    private readonly AnthropicClient _client;

    public AnthropicProvider(LlmConfig cfg)
    {
        _cfg = cfg;
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")) &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_AUTH_TOKEN")))
        {
            throw new InvalidOperationException(
                "ANTHROPIC_API_KEY nije postavljen. Postavite ključ u okruženje ili pokrenite s '--llm agent' (Claude Code / chat bridge).");
        }
        // Reads ANTHROPIC_API_KEY (or other SDK credential sources) automatically.
        _client = new AnthropicClient { MaxRetries = 4, Timeout = TimeSpan.FromMinutes(15) };
    }

    public string Name => "anthropic";
    public string Model => _cfg.Model;

    public async Task<LlmResult> CompleteAsync(LlmRequest request, string requestHash, CancellationToken ct)
    {
        var content = new List<BetaContentBlockParam>();
        if (!string.IsNullOrWhiteSpace(request.Context))
        {
            content.Add(new BetaTextBlockParam
            {
                Text = request.Context,
                CacheControl = new BetaCacheControlEphemeral(),
            });
        }

        foreach (var img in request.Images)
        {
            var (bytes, mediaType) = ImageOps.PrepareForLlm(img.Path, _cfg.MaxImageEdge);
            content.Add(new BetaTextBlockParam { Text = $"[Slika: {img.Label}]" });
            content.Add(new BetaImageBlockParam
            {
                Source = new BetaBase64ImageSource
                {
                    Data = Convert.ToBase64String(bytes),
                    MediaType = mediaType == "image/png" ? MediaType.ImagePng : MediaType.ImageJpeg,
                },
            });
        }

        content.Add(new BetaTextBlockParam { Text = request.Task });

        var schema = new Dictionary<string, JsonElement>();
        foreach (var (k, v) in request.Schema)
            schema[k] = JsonSerializer.SerializeToElement(v);

        var parameters = new MessageCreateParams
        {
            Model = _cfg.Model,
            MaxTokens = request.MaxTokens ?? _cfg.MaxTokens,
            System = new List<BetaTextBlockParam>
            {
                new() { Text = request.System, CacheControl = new BetaCacheControlEphemeral() },
            },
            Messages = [new BetaUserMessageParam { Content = content }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = ParseEffort(_cfg.Effort),
                Format = new BetaJsonOutputFormat { Schema = schema },
            },
            Betas = _cfg.ServerSideFallback ? ["server-side-fallback-2026-07-01"] : null,
            Fallbacks = _cfg.ServerSideFallback ? (BetaFallbacksParam)new Default() : null,
        };

        var sw = Stopwatch.StartNew();
        var text = new StringBuilder();
        var usage = new LlmUsage();
        string? stopReason = null;

        try
        {
            await foreach (var ev in _client.Beta.Messages.CreateStreaming(parameters).WithCancellation(ct))
            {
                if (ev.TryPickStart(out var start))
                {
                    usage.InputTokens = start.Message.Usage.InputTokens;
                    usage.CacheReadTokens = start.Message.Usage.CacheReadInputTokens ?? 0;
                    usage.CacheCreationTokens = start.Message.Usage.CacheCreationInputTokens ?? 0;
                }
                else if (ev.TryPickContentBlockDelta(out var delta) && delta.Delta.TryPickText(out var t))
                {
                    text.Append(t.Text);
                }
                else if (ev.TryPickDelta(out var md))
                {
                    usage.OutputTokens = md.Usage.OutputTokens;
                    stopReason = md.Delta.StopReason?.ToString();
                }
            }
        }
        catch (AnthropicRateLimitException ex)
        {
            throw new InvalidOperationException($"Claude API rate limit (nakon ponovnih pokušaja): {ex.Message}", ex);
        }
        catch (AnthropicApiException ex)
        {
            throw new InvalidOperationException($"Claude API greška: {ex.Message}", ex);
        }

        sw.Stop();

        // StopReason may stringify as the wire value ("max_tokens") or the enum name ("MaxTokens").
        var stop = (stopReason ?? "").Replace("_", "").ToLowerInvariant();
        if (stop.Contains("refusal"))
            throw new InvalidOperationException($"Model je odbio zahtjev '{request.Name}' (stop_reason=refusal).");
        if (stop.Contains("maxtokens"))
            throw new InvalidOperationException($"Odgovor za '{request.Name}' je prekinut (max_tokens). Povećajte Llm:MaxTokens.");

        return new LlmResult
        {
            Json = Core.Json.ExtractJsonObject(text.ToString()),
            Provider = Name,
            Model = _cfg.Model,
            Usage = usage,
            DurationMs = sw.ElapsedMilliseconds,
        };
    }

    private static Effort ParseEffort(string effort) => effort.ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "xhigh" => Effort.Xhigh,
        "max" => Effort.Max,
        _ => Effort.High,
    };
}
