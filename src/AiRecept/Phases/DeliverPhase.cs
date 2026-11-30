using System.Text;
using AiRecept.Audio;
using AiRecept.Core;
using AiRecept.Models;
using AiRecept.Rendering;

namespace AiRecept.Phases;

/// <summary>Phase 6 – delivery: packages the three posts, an Instagram-style preview, the report and the full prompt trace.</summary>
public sealed partial class DeliverPhase : IPhase
{
    private readonly IReadOnlyList<IPhase> _allPhases;
    public DeliverPhase(IReadOnlyList<IPhase> allPhases) => _allPhases = allPhases;

    public string Name => "deliver";
    public string Title => "Faza 6 · Isporuka";
    public string Input => "Sve prethodne faze.";
    public string Work => "Slaže Objava_1..3 (mediji + opis + alt tekst + obrazloženje), preview.html (izgled kao na Instagramu), REPORT.md, izvore, promptove i trag svih LLM poziva. Renderi koji nedostaju prvo se ponovno izrade, a prethodna isporuka zamjenjuje se tek potpunom novom.";
    public string Output => "06_delivery/ (spremno za predaju)";

    public static string ManifestPath(RunContext ctx) => Path.Combine(ctx.DeliveryDir, "manifest.json");
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { ManifestPath(ctx), Path.Combine(ctx.DeliveryDir, "preview.html") };

    public async Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.Load<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));
        var plan = Json.Load<ContentPlan>(PlanPhase.ResultPath(ctx));
        var review = Json.Load<ReviewReport>(ReviewPhase.ResultPath(ctx));
        var rebuilt = await RebuildMissingMediaAsync(ctx, sv, research, analysis, plan, ct);

        // The package is built next to the old delivery and swapped in only when it is complete: whatever goes
        // wrong on the way, the previous delivery (and its media) is still there.
        var outDir = Path.Combine(ctx.RunDir, "06_delivery.new");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
        try
        {
            var posts = new List<DeliveredPost>();
            foreach (var concept in plan.Posts)
                posts.Add(await PackAsync(ctx, research, review, concept, rebuilt.Contains(concept.Number), outDir, ct));

            // supporting documents
            Copy(Path.Combine(ctx.ResearchDir, "facts.md"), Path.Combine(outDir, "izvori_i_cinjenice.md"));
            Copy(Path.Combine(ctx.AnalysisDir, "brand_analysis.md"), Path.Combine(outDir, "analiza_brenda.md"));
            Copy(Path.Combine(ctx.PlanDir, "content_plan.md"), Path.Combine(outDir, "plan_sadrzaja.md"));
            Copy(Path.Combine(ctx.ReviewDir, "review.md"), Path.Combine(outDir, "provjera_i_dorada.md"));
            sv.Prompts.Snapshot(Path.Combine(outDir, "promptovi"));
            var trace = Path.Combine(outDir, "llm_trace");
            Directory.CreateDirectory(trace);
            foreach (var f in Directory.GetFiles(ctx.LlmDir).Where(f => f.EndsWith(".request.md") || f.EndsWith(".response.json") || f.EndsWith(".meta.json")))
                File.Copy(f, Path.Combine(trace, Path.GetFileName(f)), true);

            Json.Save(Path.Combine(outDir, Path.GetFileName(ManifestPath(ctx))), Manifest(ctx, sv, brief, posts));
            Files.WriteAtomic(Path.Combine(outDir, "preview.html"), PreviewHtml(brief, research, analysis, plan, posts, ctx));
            Files.WriteAtomic(Path.Combine(outDir, "REPORT.md"), Report(ctx, sv, brief, research, analysis, plan, posts));
            Publish(outDir, ctx.DeliveryDir);
        }
        finally
        {
            if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
        }
        ctx.Log.Ok($"Isporuka spremna: {ctx.Rel(ctx.DeliveryDir)} (otvorite preview.html).");
    }

    /// <summary>
    /// Slides and reels in 04_create are not stored in the repository/ZIP, so a fresh copy of a finished run has none.
    /// They are rendered again from spec.json. Returns the numbers of the posts that were rendered.
    /// </summary>
    private static async Task<HashSet<int>> RebuildMissingMediaAsync(RunContext ctx, PhaseServices sv, ResearchResult research,
        BrandAnalysis analysis, ContentPlan plan, CancellationToken ct)
    {
        var rebuilt = new HashSet<int>();
        PostProducer? producer = null;
        try
        {
            foreach (var concept in plan.Posts)
            {
                var spec = Json.Load<PostSpec>(PostProducer.SpecPath(ctx, concept.Number));
                var noSlides = spec.Slides.Any(s => !File.Exists(PostProducer.SlidePath(ctx, concept.Number, s.Index)));
                var noReel = concept.Format == PostFormat.Reel && ctx.Config.Video.Enabled
                             && !File.Exists(PostProducer.VideoPath(ctx, concept.Number)) && ReelRenderer.FfmpegAvailable(ctx.Config.Video);
                if (!noSlides && !noReel) continue;
                ctx.Log.Info($"Objava {concept.Number}: renderi nedostaju – ponovno ih izrađujem iz spec.json{(noReel ? " (reel traje minutu-dvije)" : "")}.");
                producer ??= new PostProducer(ctx, research, analysis, sv.Images);
                await producer.RenderAsync(spec, ct, withVideo: noReel);
                rebuilt.Add(concept.Number);
            }
        }
        finally
        {
            producer?.Dispose();
        }
        return rebuilt;
    }

    /// <summary>Puts one post into the package. Throws when a slide is missing – a delivery without media is never "done".</summary>
    private static async Task<DeliveredPost> PackAsync(RunContext ctx, ResearchResult research, ReviewReport review, PostConcept concept,
        bool rebuilt, string outDir, CancellationToken ct)
    {
        var n = concept.Number;
        var spec = Json.Load<PostSpec>(PostProducer.SpecPath(ctx, n));
        var folder = $"Objava_{n}_{Files.SafeName(PlanPhase.FormatHr(concept.Format))}";
        var dst = Path.Combine(outDir, folder);
        Directory.CreateDirectory(dst);
        var log = review.Posts.FirstOrDefault(p => p.PostNumber == n);
        var dp = new DeliveredPost
        {
            Concept = concept, Spec = spec, Folder = folder, Review = log, OwnTrack = ReelRenderer.UsesOwnTrack(ctx.Config.Video),
            Sound = log is null || log.Audio == AudioReport.None.Summary ? "" : log.Audio,
        };

        var isReel = concept.Format == PostFormat.Reel;
        foreach (var s in spec.Slides)
        {
            var from = PostProducer.SlidePath(ctx, n, s.Index);
            if (!File.Exists(from)) throw new InvalidOperationException($"Objava {n}: nedostaje slajd {s.Index}. Prethodna isporuka nije mijenjana.");
            var name = isReel ? $"kadar_{s.Index:00}.png" : $"objava{n}_slajd_{s.Index:00}.png";
            File.Copy(from, Path.Combine(dst, name), true);
            dp.Media.Add($"{folder}/{name}");
        }
        if (dp.Media.Count == 0) throw new InvalidOperationException($"Objava {n} nema nijedan slajd. Prethodna isporuka nije mijenjana.");

        if (isReel)
        {
            var name = $"objava{n}_reel.mp4";
            var video = PostProducer.VideoPath(ctx, n);
            var previous = Path.Combine(ctx.DeliveryDir, folder, name);
            if (rebuilt && File.Exists(video))
            {
                var sound = await AudioProbe.MeasureAsync(video, ctx.Config.Video, ct);
                if (AudioProbe.Check(sound, ctx.Config.Video).FirstOrDefault(i => i.Severity == "blocker") is { } blocker)
                    throw new InvalidOperationException($"Objava {n}: {blocker.Message} Prethodna isporuka nije mijenjana.");
                dp.Sound = sound.HasAudio ? sound.Summary : "";
            }
            else if (!File.Exists(video) && ctx.Config.Video.Enabled)
            {
                var keep = File.Exists(previous);
                ctx.Log.Warn($"Objava {n}: bez ffmpega se reel ne može izraditi – {(keep ? "zadržan je MP4 iz prethodne isporuke" : "isporučen je samo niz kadrova (PNG)")}.");
                if (keep) video = previous;
            }
            if (File.Exists(video))
            {
                File.Copy(video, Path.Combine(dst, name), true);
                dp.Video = $"{folder}/{name}";
                File.Copy(Path.Combine(dst, Path.GetFileName(dp.Media[0])), Path.Combine(dst, "naslovnica_reela.png"), true);
                dp.Cover = $"{folder}/naslovnica_reela.png";
            }
        }
        Files.WriteAtomic(Path.Combine(dst, "opis_objave.txt"), PostProducer.CaptionWithHashtags(spec));
        Files.WriteAtomic(Path.Combine(dst, "alt_tekst.txt"), spec.AltText);
        Files.WriteAtomic(Path.Combine(dst, "objava.md"), PostMarkdown(dp, research));
        return dp;
    }

    /// <summary>
    /// Swaps the finished package in: new and changed files first, leftovers of the old delivery last, so nothing is
    /// ever missing in between. Unchanged files are left alone (they may be open in a viewer or player).
    /// </summary>
    private static void Publish(string from, string to)
    {
        var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(from, f)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            string source = Path.Combine(from, f), target = Path.Combine(to, f);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Unlocked(f, () =>
            {
                if (!File.Exists(target) || Hashing.Sha256File(source) != Hashing.Sha256File(target)) File.Move(source, target, overwrite: true);
            });
        }
        foreach (var old in Directory.GetFiles(to, "*", SearchOption.AllDirectories).Where(o => !files.Contains(Path.GetRelativePath(to, o))))
            Unlocked(Path.GetRelativePath(to, old), () => File.Delete(old));
        foreach (var dir in Directory.GetDirectories(to, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    private static void Unlocked(string file, Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"Datoteka {file} otvorena je u drugom programu. Zatvorite je i ponovite naredbu – ništa nije izgubljeno. ({ex.Message})", ex);
        }
    }

    private sealed class DeliveredPost
    {
        public required PostConcept Concept { get; init; }
        public required PostSpec Spec { get; init; }
        public required string Folder { get; init; }
        public PostReviewLog? Review { get; init; }
        public List<string> Media { get; } = new();
        public string? Video { get; set; }
        public string? Cover { get; set; }
        /// <summary>Measured sound of the delivered reel (empty = silent).</summary>
        public string Sound { get; set; } = "";
        /// <summary>The reel uses the user's own track (Video:AudioPath) instead of the composed one.</summary>
        public bool OwnTrack { get; init; }
    }

    private const string SoundNote = "Instrumentalna podloga bez govora; rezovi scena padaju na dobu glazbe. Zadano je originalna skladba sintetizirana u receptu (bez tuđih snimaka i uzoraka), a umjesto nje može se zadati vlastita (`Video:AudioPath`).";

    private const string OwnTrackNote = "Vlastita podloga zadana preko `Video:AudioPath`.";

    private static string Audio(DeliveredPost p) => p.Video is null ? "" : p.Sound;

    private static void Copy(string from, string to)
    {
        if (File.Exists(from)) File.Copy(from, to, true);
    }

    private static string PostMarkdown(DeliveredPost p, ResearchResult r)
    {
        var c = p.Concept;
        var s = p.Spec;
        var sb = new StringBuilder();
        sb.AppendLine($"# Objava {c.Number}: {c.WorkingTitle}");
        sb.AppendLine();
        sb.AppendLine($"- **Format:** {PlanPhase.FormatHr(c.Format)} ({s.Slides.Count} {(c.Format == PostFormat.Reel ? "scena" : "slajd(ova)")}{(p.Video is not null ? $", MP4 1080×1920{(Audio(p).Length > 0 ? " sa zvukom" : "")}" : c.Format is PostFormat.StorySequence ? ", 1080×1920" : ", 1080×1350")})");
        sb.AppendLine($"- **Cilj:** {PlanPhase.GoalHr(c.Goal)} · **metrika uspjeha:** {c.PrimaryMetric}");
        sb.AppendLine($"- **Koncept:** {c.Concept}");
        sb.AppendLine($"- **Zašto odgovara brendu:** {c.WhyItFitsBrand}");
        sb.AppendLine($"- **Art direkcija:** {s.DesignRationale}");
        if (Audio(p).Length > 0) sb.AppendLine($"- **Zvuk:** {(p.OwnTrack ? OwnTrackNote : SoundNote)} Izmjereno: {Audio(p)}.");
        sb.AppendLine();
        sb.AppendLine("## Opis objave (caption)");
        sb.AppendLine();
        sb.AppendLine("```text");
        sb.AppendLine(PostProducer.CaptionWithHashtags(s));
        sb.AppendLine("```");
        sb.AppendLine();
        sb.AppendLine($"**Alt tekst:** {s.AltText}");
        sb.AppendLine();
        sb.AppendLine("## Slajdovi");
        sb.AppendLine();
        foreach (var sl in s.Slides)
        {
            var parts = new[] { sl.Kicker, sl.Headline.Replace("**", ""), sl.Subheadline, sl.StatValue, sl.StatLabel, sl.Body }
                .Where(x => !string.IsNullOrWhiteSpace(x));
            sb.AppendLine($"{sl.Index}. `{sl.Template}` / `{sl.Background}` – {string.Join(" · ", parts)}" +
                          (sl.Bullets.Count > 0 ? $" · {string.Join(" / ", sl.Bullets)}" : "") +
                          (sl.Items.Count > 0 ? $" · {string.Join(" / ", sl.Items.Select(i => $"{i.Label} {i.Title}"))}" : "") +
                          (sl.AssetIds.Count > 0 ? $" · slike: {string.Join(", ", sl.AssetIds)}" : ""));
        }
        sb.AppendLine();
        sb.AppendLine("## Činjenice na kojima se objava temelji");
        sb.AppendLine();
        foreach (var id in s.FactIdsUsed.Distinct())
        {
            var f = r.Facts.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            var src = f is null ? null : r.Sources.FirstOrDefault(x => x.Id == f.SourceId);
            sb.AppendLine(f is null ? $"- {id}: (nije pronađeno)" : $"- **{f.Id}** {f.Text} — izvor: {src?.Url}");
        }
        foreach (var calc in s.Calculations)
            sb.AppendLine($"- Izračun: {calc.Display} = `{calc.Expression}` ({calc.Explanation}; {string.Join(", ", calc.FactIds)})");
        if (p.Review is { } rv)
        {
            var last = rv.Iterations.LastOrDefault();
            sb.AppendLine();
            sb.AppendLine("## Provjera");
            sb.AppendLine();
            if (last is not null)
                sb.AppendLine($"- Ocjene modela (zadnji krug): brend {last.Scores.BrandConsistency}/10, čitljivost {last.Scores.Legibility}/10, točnost proizvoda {last.Scores.ProductAccuracy}/10, tekst {last.Scores.CopyQuality}/10, cilj {last.Scores.GoalFit}/10");
            sb.AppendLine($"- Krugova dorade: {rv.Iterations.Count(i => i.SpecChanged)} · ljudskih dorada: {rv.HumanRevisions.Count}");
            var open = rv.FinalChecks.Issues.Concat(rv.FinalPlatformIssues).Concat(rv.FinalRenderIssues).ToList();
            sb.AppendLine($"- Završne automatske provjere: {(open.Count == 0 ? "sve prošle ✅" : string.Join("; ", open.Select(i => i.Message)))}");
            sb.AppendLine($"- Odobrenje: {rv.Approval}");
        }
        return sb.ToString();
    }

    private object Manifest(RunContext ctx, PhaseServices sv, Brief brief, List<DeliveredPost> posts) => new
    {
        run_id = ctx.RunId,
        tool_version = RunContext.ToolVersion,
        generated_at = DateTimeOffset.Now,
        brand = brief.BrandName,
        instagram = $"https://www.instagram.com/{brief.InstagramHandle}/",
        llm = new { provider = sv.Llm.ProviderName, model = sv.Llm.Model, effort = ctx.Config.Llm.Effort },
        images = new { provider = sv.Images.Name },
        phases = ctx.State.Phases.Select(p => new { p.Name, status = p.Status.ToString(), duration_ms = p.DurationMs, wait_ms = p.WaitMs, p.Executions }),
        llm_calls = ctx.State.LlmCalls.Where(c => c.Status != "superseded"),
        generations = ctx.State.Generations,
        posts = posts.Select(p => new { number = p.Concept.Number, format = p.Concept.Format.ToString(), goal = p.Concept.Goal.ToString(), folder = p.Folder, media = p.Media, video = p.Video, audio = Audio(p) }),
    };

    // ------------------------------------------------------------------ REPORT.md

    private string Report(RunContext ctx, PhaseServices sv, Brief brief, ResearchResult r, BrandAnalysis a, ContentPlan plan, List<DeliveredPost> posts)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# AiRecept – izvještaj izvođenja `{ctx.RunId}`");
        sb.AppendLine();
        sb.AppendLine($"**Brend:** {brief.BrandName} · **Instagram:** https://www.instagram.com/{brief.InstagramHandle}/ · **Web:** {brief.WebsiteUrl}");
        sb.AppendLine();
        sb.AppendLine($"**Zašto ovaj brend:** {brief.WhyThisBrand}");
        sb.AppendLine();
        sb.AppendLine("## Modeli, alati i postavke");
        sb.AppendLine();
        sb.AppendLine($"- LLM: **{sv.Llm.ProviderName}** · model `{sv.Llm.Model}` · effort `{ctx.Config.Llm.Effort}` · strukturirani JSON izlaz (shema iz C# modela)");
        sb.AppendLine($"- Slike: **{sv.Images.Name}** (proizvodi, logo i tekst se uvijek komponiraju iz službenih asseta)");
        sb.AppendLine($"- Render: SkiaSharp (C#), font `{r.BrandKit.FontFamily}` · video: ffmpeg (H.264 + AAC) · zvuk: {(!ctx.Config.Video.Audio ? "isključen" : ReelRenderer.UsesOwnTrack(ctx.Config.Video) ? "vlastita podloga (`Video:AudioPath`)" : "podloga složena u kodu (`Audio/Soundtrack.cs`)")} · .NET {Environment.Version}");
        sb.AppendLine();
        sb.AppendLine("## Faze recepta (ulaz → rad → izlaz) i vrijeme");
        sb.AppendLine();
        sb.AppendLine("| Faza | Ulaz | Što radi | Izlaz | Rad računala (zadnje izvođenje) | Čekanje API modela |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var ph in _allPhases)
        {
            var st = ctx.State.Phases.FirstOrDefault(p => p.Name == ph.Name);
            sb.AppendLine($"| {ph.Title} | {ph.Input} | {ph.Work} | `{ph.Output}` | {(st?.DurationMs ?? 0) / 1000.0:0.0} s | {(st?.WaitMs ?? 0) / 1000.0:0.0} s |");
        }
        sb.AppendLine();
        var llmMs = ctx.State.LlmCalls.Where(c => c.Status is "ok").Sum(c => c.DurationMs);
        var genMs = ctx.State.Generations.Sum(g => g.DurationMs);
        sb.AppendLine($"Ukupno vrijeme modela (LLM; u agent načinu mjereno od zahtjeva do odgovora, po pozivu): **{llmMs / 60000.0:0.0} min** · lokalno renderiranje i video (sva izvođenja): **{genMs / 1000.0:0.0} s**. U agent načinu tokeni nisu dostupni (0).");
        sb.AppendLine();
        sb.AppendLine("## LLM pozivi");
        sb.AppendLine();
        sb.AppendLine("| Poziv | Faza | Provider / model | Status | Ulaz tok. | Izlaz tok. | Cache read | Trajanje |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var c in ctx.State.LlmCalls.Where(c => c.Status != "superseded").OrderBy(c => c.Name, StringComparer.Ordinal))
            sb.AppendLine($"| `{c.Name}` | {c.Phase} | {c.Provider} / {c.Model} | {c.Status} | {c.InputTokens} | {c.OutputTokens} | {c.CacheReadTokens} | {c.DurationMs / 1000.0:0.0} s |");
        sb.AppendLine();
        sb.AppendLine("Puni zahtjevi i odgovori: `llm_trace/` (svaki `*.request.md` je točan prompt, `*.response.json` odgovor).");
        sb.AppendLine();
        sb.AppendLine("## Izvori");
        sb.AppendLine();
        sb.AppendLine("| ID | Vrsta | Status | URL | Napomena |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var s in r.Sources) sb.AppendLine($"| {s.Id} | {s.Kind} | {s.Status} | {s.Url} | {s.Notes.Replace("|", "/")} |");
        sb.AppendLine();
        sb.AppendLine("Nedostupni ili djelomični izvori i utjecaj na zaključke:");
        foreach (var u in a.UnavailableSources) sb.AppendLine($"- **{u.Source}** – {u.Reason} → {u.Impact}");
        sb.AppendLine();
        sb.AppendLine("## Analiza brenda (sažetak)");
        sb.AppendLine();
        sb.AppendLine(a.Summary);
        var claims = a.Sections.SelectMany(s => s.Claims).ToList();
        sb.AppendLine();
        sb.AppendLine($"Tvrdnji: {claims.Count} (provjereno {claims.Count(c => c.Status == ClaimStatus.Verified)}, pretpostavki {claims.Count(c => c.Status == ClaimStatus.Assumption)}). Detalji: `analiza_brenda.md`.");
        sb.AppendLine();
        sb.AppendLine("## Tri objave");
        sb.AppendLine();
        foreach (var p in posts)
        {
            var c = p.Concept;
            sb.AppendLine($"### Objava {c.Number} – {c.WorkingTitle}");
            sb.AppendLine();
            sb.AppendLine($"- Format: **{PlanPhase.FormatHr(c.Format)}** · cilj: **{PlanPhase.GoalHr(c.Goal)}** · metrika: {c.PrimaryMetric}");
            sb.AppendLine($"- Obrazloženje: {c.WhyItFitsBrand}");
            sb.AppendLine($"- Datoteke: `{p.Folder}/` ({p.Media.Count} slika{(p.Video is not null ? " + MP4" : "")}){(Audio(p).Length > 0 ? $" · zvuk: {Audio(p)}" : "")}");
            if (p.Review?.Iterations.LastOrDefault() is { } last)
                sb.AppendLine($"- Provjera: brend {last.Scores.BrandConsistency}/10, čitljivost {last.Scores.Legibility}/10, proizvod {last.Scores.ProductAccuracy}/10, tekst {last.Scores.CopyQuality}/10, cilj {last.Scores.GoalFit}/10 · {p.Review.Approval}");
            sb.AppendLine();
        }
        sb.AppendLine("## Ponovljivost");
        sb.AppendLine();
        sb.AppendLine("- **Isto pri ponavljanju:** izvori, činjenice, brand kit (boje, font, logo), predlošci i render – deterministički; ponovno pokretanje istog izvođenja koristi spremljene odgovore (hash zahtjeva).");
        sb.AppendLine("- **Može varirati:** formulacije, izbor koncepta/predloška i rasporeda u novom izvođenju (LLM), aktualne cijene i dostupnost na webu, Instagram opažanja.");
        sb.AppendLine("- **Potrebno za ponovno izvršavanje:** .NET 8 SDK, internet, `ANTHROPIC_API_KEY` (ili Claude Code u agent načinu), opcionalno ffmpeg (reel) i ključ za slikovni model; ljudska radnja: ručno zabilježiti Instagram opažanja (Instagram blokira automatsko čitanje objava) i odobriti objave.");
        return sb.ToString();
    }
}
