using System.Net;
using System.Text;
using AiRecept.Core;
using AiRecept.Models;

namespace AiRecept.Phases;

/// <summary>Phase 6 – delivery: packages the three posts, an Instagram-style preview, the report and the full prompt trace.</summary>
public sealed class DeliverPhase : IPhase
{
    private readonly IReadOnlyList<IPhase> _allPhases;
    public DeliverPhase(IReadOnlyList<IPhase> allPhases) => _allPhases = allPhases;

    public string Name => "deliver";
    public string Title => "Faza 6 · Isporuka";
    public string Input => "Sve prethodne faze.";
    public string Work => "Slaže Objava_1..3 (mediji + opis + alt tekst + obrazloženje), preview.html (izgled kao na Instagramu), REPORT.md, izvore, promptove i trag svih LLM poziva.";
    public string Output => "06_delivery/ (spremno za predaju)";

    public static string ManifestPath(RunContext ctx) => Path.Combine(ctx.DeliveryDir, "manifest.json");
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { ManifestPath(ctx), Path.Combine(ctx.DeliveryDir, "preview.html") };

    public Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.Load<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));
        var plan = Json.Load<ContentPlan>(PlanPhase.ResultPath(ctx));
        var review = Json.Load<ReviewReport>(ReviewPhase.ResultPath(ctx));
        var outDir = ctx.DeliveryDir;

        // clean previous deliveries (keep the folder)
        foreach (var d in Directory.GetDirectories(outDir)) Directory.Delete(d, recursive: true);
        foreach (var f in Directory.GetFiles(outDir)) File.Delete(f);

        var posts = new List<DeliveredPost>();
        foreach (var concept in plan.Posts)
        {
            var spec = Json.Load<PostSpec>(PostProducer.SpecPath(ctx, concept.Number));
            var srcDir = PostProducer.PostDir(ctx, concept.Number);
            var folder = $"Objava_{concept.Number}_{Files.SafeName(PlanPhase.FormatHr(concept.Format))}";
            var dst = Path.Combine(outDir, folder);
            Directory.CreateDirectory(dst);
            var dp = new DeliveredPost { Concept = concept, Spec = spec, Folder = folder, Review = review.Posts.FirstOrDefault(p => p.PostNumber == concept.Number) };

            var isReel = concept.Format == PostFormat.Reel;
            foreach (var s in spec.Slides)
            {
                var from = Path.Combine(srcDir, $"slide_{s.Index:00}.png");
                if (!File.Exists(from)) continue;
                var name = isReel ? $"kadar_{s.Index:00}.png" : $"objava{concept.Number}_slajd_{s.Index:00}.png";
                File.Copy(from, Path.Combine(dst, name), true);
                dp.Media.Add($"{folder}/{name}");
            }
            var video = Path.Combine(srcDir, "reel.mp4");
            if (isReel && File.Exists(video))
            {
                File.Copy(video, Path.Combine(dst, $"objava{concept.Number}_reel.mp4"), true);
                dp.Video = $"{folder}/objava{concept.Number}_reel.mp4";
                if (dp.Media.Count > 0)
                {
                    File.Copy(Path.Combine(dst, Path.GetFileName(dp.Media[0])), Path.Combine(dst, "naslovnica_reela.png"), true);
                    dp.Cover = $"{folder}/naslovnica_reela.png";
                }
            }
            Files.WriteAtomic(Path.Combine(dst, "opis_objave.txt"), PostProducer.CaptionWithHashtags(spec));
            Files.WriteAtomic(Path.Combine(dst, "alt_tekst.txt"), spec.AltText);
            Files.WriteAtomic(Path.Combine(dst, "objava.md"), PostMarkdown(dp, research));
            posts.Add(dp);
        }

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

        var manifest = Manifest(ctx, sv, brief, posts);
        Json.Save(ManifestPath(ctx), manifest);
        Files.WriteAtomic(Path.Combine(outDir, "preview.html"), PreviewHtml(brief, research, analysis, plan, posts, ctx));
        Files.WriteAtomic(Path.Combine(outDir, "REPORT.md"), Report(ctx, sv, brief, research, analysis, plan, posts));
        ctx.Log.Ok($"Isporuka spremna: {ctx.Rel(outDir)} (otvorite preview.html).");
        return Task.CompletedTask;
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
    }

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
        sb.AppendLine($"- **Format:** {PlanPhase.FormatHr(c.Format)} ({s.Slides.Count} {(c.Format == PostFormat.Reel ? "scena" : "slajd(ova)")}{(p.Video is not null ? ", MP4 1080×1920" : c.Format is PostFormat.StorySequence ? ", 1080×1920" : ", 1080×1350")})");
        sb.AppendLine($"- **Cilj:** {PlanPhase.GoalHr(c.Goal)} · **metrika uspjeha:** {c.PrimaryMetric}");
        sb.AppendLine($"- **Koncept:** {c.Concept}");
        sb.AppendLine($"- **Zašto odgovara brendu:** {c.WhyItFitsBrand}");
        sb.AppendLine($"- **Art direkcija:** {s.DesignRationale}");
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
        posts = posts.Select(p => new { number = p.Concept.Number, format = p.Concept.Format.ToString(), goal = p.Concept.Goal.ToString(), folder = p.Folder, media = p.Media, video = p.Video }),
    };

    // ------------------------------------------------------------------ preview.html

    private static string H(string s) => WebUtility.HtmlEncode(s ?? "");

    private static string CaptionHtml(string caption, IEnumerable<string> tags)
    {
        var body = H(caption).Replace("\n", "<br>");
        var t = string.Join(" ", tags.Select(x => $"<span class=\"tag\">{H(x)}</span>"));
        return body + (t.Length > 0 ? "<br><br>" + t : "");
    }

    private static string PreviewHtml(Brief brief, ResearchResult r, BrandAnalysis a, ContentPlan plan, List<DeliveredPost> posts, RunContext ctx)
    {
        var k = r.BrandKit;
        var avatar = "";
        var mark = string.IsNullOrEmpty(k.FaviconPng) ? "" : ctx.Abs(k.FaviconPng);
        if (File.Exists(mark)) avatar = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(mark));

        var sb = new StringBuilder();
        sb.Append($$"""
<!doctype html>
<html lang="hr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{{H(brief.BrandName)}} – tri objave (AI recept)</title>
<style>
:root{--brand:{{k.Primary}};--brand2:{{k.Secondary}};--dark:{{k.Dark}};--bg:#fafafa;--card:#fff;--text:#111;--muted:#737373;--line:#dbdbdb}
@media (prefers-color-scheme: dark){:root{--bg:#0b0b0b;--card:#161616;--text:#f2f2f2;--muted:#a3a3a3;--line:#2a2a2a} }
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.45 -apple-system,BlinkMacSystemFont,"Segoe UI",Inter,Roboto,Helvetica,Arial,sans-serif}
header.top{max-width:1320px;margin:0 auto;padding:28px 16px 8px}
header.top h1{font-size:26px;margin:0 0 6px;letter-spacing:-.02em}header.top p{margin:4px 0;color:var(--muted)}
.swatches{display:flex;gap:8px;flex-wrap:wrap;margin:12px 0}.sw{display:flex;align-items:center;gap:6px;font-size:12px;color:var(--muted)}.sw i{width:22px;height:22px;border-radius:6px;display:inline-block;border:1px solid var(--line)}
main{max-width:1320px;margin:0 auto;padding:8px 16px 48px;display:grid;grid-template-columns:repeat(auto-fit,minmax(340px,1fr));gap:28px;align-items:start}
.post{background:var(--card);border:1px solid var(--line);border-radius:14px;overflow:hidden}
.label{display:flex;justify-content:space-between;align-items:center;padding:10px 14px;background:var(--brand);color:#fff;font-weight:800;letter-spacing:.02em}
.label small{font-weight:600;opacity:.9}
.ighead{display:flex;align-items:center;gap:10px;padding:10px 12px}.ighead img{width:34px;height:34px;border-radius:50%;object-fit:cover;border:2px solid var(--brand)}
.ighead b{font-size:14px}.ighead span{color:var(--muted);font-size:12px;display:block}
.media{position:relative;background:#000}.track{display:flex;overflow-x:auto;scroll-snap-type:x mandatory;scrollbar-width:none}.track::-webkit-scrollbar{display:none}
.track img{width:100%;flex:0 0 100%;scroll-snap-align:start;display:block}
.media video{width:100%;display:block;aspect-ratio:9/16;background:#000}
.dots{display:flex;justify-content:center;gap:5px;padding:8px 0 2px}.dots i{width:6px;height:6px;border-radius:50%;background:var(--line)}.dots i.on{background:var(--brand)}
.nav{position:absolute;top:50%;transform:translateY(-50%);width:30px;height:30px;border-radius:50%;border:0;background:rgba(255,255,255,.85);color:#111;font-size:18px;cursor:pointer}
.nav.l{left:8px}.nav.r{right:8px}
.actions{display:flex;gap:14px;padding:8px 12px 2px}.actions svg{width:24px;height:24px;stroke:var(--text);fill:none;stroke-width:1.8}.actions .save{margin-left:auto}
.caption{padding:6px 12px 12px;font-size:14px;white-space:normal}.caption b{margin-right:4px}.tag{color:#4a7bd0}
.meta{border-top:1px solid var(--line);padding:12px 14px;font-size:13px;color:var(--text)}.meta dt{font-weight:700;margin-top:8px}.meta dd{margin:2px 0 0;color:var(--muted)}
.files{padding:0 14px 14px;font-size:12px;color:var(--muted)}.files a{color:inherit}
footer{max-width:1320px;margin:0 auto;padding:0 16px 40px;color:var(--muted);font-size:13px}
</style>
</head>
<body>
<header class="top">
<h1>{{H(brief.BrandName)}} · @{{H(brief.InstagramHandle)}} – tri gotove objave</h1>
<p>{{H(plan.StrategyNote)}}</p>
<p>Demonstracija (nije objavljeno). Generirano receptom <b>AiRecept {{RunContext.ToolVersion}}</b> · run <code>{{H(ctx.RunId)}}</code> · {{DateTimeOffset.Now:dd. MM. yyyy.}}</p>
<div class="swatches">
""");
        foreach (var (hex, role) in new[] { (k.Primary, "primarna"), (k.Secondary, "sekundarna"), (k.Dark, "tamna"), (k.Light, "svijetla") }
                     .Concat(a.Palette.Where(p => p.Role == "seasonal").Select(p => (p.Hex, "sezonska"))))
            sb.Append($"<span class=\"sw\"><i style=\"background:{H(hex)}\"></i>{H(hex)} {H(role)}</span>");
        sb.Append("</div></header>\n<main>\n");

        foreach (var p in posts)
        {
            var c = p.Concept;
            sb.Append($"<article class=\"post\" id=\"objava{c.Number}\">\n<div class=\"label\">OBJAVA {c.Number}<small>{H(PlanPhase.FormatHr(c.Format))} · {H(PlanPhase.GoalHr(c.Goal))}</small></div>\n");
            sb.Append($"<div class=\"ighead\">{(avatar.Length > 0 ? $"<img src=\"{avatar}\" alt=\"\">" : "")}<div><b>{H(brief.InstagramHandle)}</b><span>{H(brief.BrandName)} · demo</span></div></div>\n");
            sb.Append("<div class=\"media\">");
            if (p.Video is not null)
                sb.Append($"<video src=\"{H(p.Video)}\" poster=\"{H(p.Cover ?? "")}\" controls muted loop playsinline preload=\"metadata\"></video>");
            else
            {
                sb.Append($"<div class=\"track\" data-track>");
                foreach (var m in p.Media) sb.Append($"<img src=\"{H(m)}\" alt=\"{H(p.Spec.AltText)}\" loading=\"lazy\">");
                sb.Append("</div>");
                if (p.Media.Count > 1) sb.Append("<button class=\"nav l\" data-prev aria-label=\"prethodni\">‹</button><button class=\"nav r\" data-next aria-label=\"sljedeći\">›</button>");
            }
            sb.Append("</div>");
            if (p.Video is null && p.Media.Count > 1)
                sb.Append("<div class=\"dots\" data-dots>" + string.Concat(p.Media.Select((_, i) => i == 0 ? "<i class=\"on\"></i>" : "<i></i>")) + "</div>");
            sb.Append("""
<div class="actions"><svg viewBox="0 0 24 24"><path d="M12 21s-7.5-4.6-9.3-9.2C1.4 8.4 3.6 5 7 5c2 0 3.4 1.1 5 3 1.6-1.9 3-3 5-3 3.4 0 5.6 3.4 4.3 6.8C19.5 16.4 12 21 12 21z"/></svg><svg viewBox="0 0 24 24"><path d="M21 12a8.5 8.5 0 0 1-12.6 7.4L3 21l1.6-5.2A8.5 8.5 0 1 1 21 12z"/></svg><svg viewBox="0 0 24 24"><path d="M22 3 9.5 13.5M22 3l-7 18-4-8-8-4z"/></svg><svg class="save" viewBox="0 0 24 24"><path d="M6 3h12v18l-6-4.5L6 21z"/></svg></div>
""");
            sb.Append($"<div class=\"caption\"><b>{H(brief.InstagramHandle)}</b>{CaptionHtml(p.Spec.Caption, p.Spec.Hashtags)}</div>\n");
            sb.Append("<dl class=\"meta\">");
            sb.Append($"<dt>Cilj i metrika</dt><dd>{H(PlanPhase.GoalHr(c.Goal))} – {H(c.PrimaryMetric)}</dd>");
            sb.Append($"<dt>Koncept</dt><dd>{H(c.Concept)}</dd>");
            sb.Append($"<dt>Zašto odgovara brendu</dt><dd>{H(c.WhyItFitsBrand)}</dd>");
            if (p.Review?.Iterations.LastOrDefault() is { } last)
                sb.Append($"<dt>Provjera</dt><dd>Brend {last.Scores.BrandConsistency}/10 · čitljivost {last.Scores.Legibility}/10 · proizvod {last.Scores.ProductAccuracy}/10 · tekst {last.Scores.CopyQuality}/10 · cilj {last.Scores.GoalFit}/10 · {H(p.Review.Approval)}</dd>");
            sb.Append("</dl>");
            sb.Append($"<div class=\"files\">Datoteke: <a href=\"{H(p.Folder)}/\">{H(p.Folder)}/</a> · <a href=\"{H(p.Folder)}/objava.md\">objava.md</a> · <a href=\"{H(p.Folder)}/opis_objave.txt\">opis_objave.txt</a></div>\n</article>\n");
        }

        sb.Append("""
</main>
<footer>Proizvodi, pakiranja i logo su službene slike brenda (komponirane, nikad generirane). Cijene i tvrdnje dolaze isključivo iz provjerenih izvora navedenih u izvori_i_cinjenice.md. Brojke reakcija namjerno nisu prikazane (demo).</footer>
<script>
document.querySelectorAll('.post').forEach(function(post){
  var track=post.querySelector('[data-track]'); if(!track) return;
  var dots=post.querySelectorAll('[data-dots] i');
  function go(d){ track.scrollBy({left:d*track.clientWidth,behavior:'smooth'}); }
  var p=post.querySelector('[data-prev]'), n=post.querySelector('[data-next]');
  if(p) p.addEventListener('click',function(){go(-1)}); if(n) n.addEventListener('click',function(){go(1)});
  track.addEventListener('scroll',function(){ var i=Math.round(track.scrollLeft/track.clientWidth); dots.forEach(function(d,j){d.classList.toggle('on',i===j)}); });
});
</script>
</body>
</html>
""");
        return sb.ToString();
    }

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
        sb.AppendLine($"- Render: SkiaSharp (C#), font `{r.BrandKit.FontFamily}` · video: ffmpeg (H.264) · .NET {Environment.Version}");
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
            sb.AppendLine($"- Datoteke: `{p.Folder}/` ({p.Media.Count} slika{(p.Video is not null ? " + MP4" : "")})");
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
