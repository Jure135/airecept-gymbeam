using System.Text;
using AiRecept.Core;
using AiRecept.Llm;
using AiRecept.Models;
using AiRecept.Rendering;

namespace AiRecept.Phases;

/// <summary>Phase 2 – brand analysis (LLM, vision): tone, audience, themes, visual style, verified vs. assumed.</summary>
public sealed class AnalysisPhase : IPhase
{
    public string Name => "analysis";
    public string Title => "Faza 2 · Analiza brenda";
    public string Input => "brief.json + research.json (izvori, činjenice, brand kit) + kontaktne slike proizvoda i Instagram objava.";
    public string Work => "Model analizira ton, publiku, teme, stil, boje, prikaz proizvoda i osoba; svaka tvrdnja je označena kao provjerena (s ID-em dokaza) ili pretpostavka.";
    public string Output => "02_analysis/brand_analysis.json + brand_analysis.md";

    public static string ResultPath(RunContext ctx) => Path.Combine(ctx.AnalysisDir, "brand_analysis.json");
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { ResultPath(ctx) };

    public async Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));

        var images = new List<LlmImage>();
        if (File.Exists(ResearchPhase.ProductSheetPath(ctx)))
            images.Add(new LlmImage(ResearchPhase.ProductSheetPath(ctx), "Kontaktna slika službenih fotografija proizvoda (ID-evi A*)"));
        if (File.Exists(ResearchPhase.InstagramSheetPath(ctx)))
            images.Add(new LlmImage(ResearchPhase.InstagramSheetPath(ctx), "Snimke Instagram profila (ručno prikupljene reference)"));
        if (research.BrandKit.LogoDarkPng.Length > 0 && File.Exists(ctx.Abs(research.BrandKit.LogoDarkPng)))
            images.Add(new LlmImage(ctx.Abs(research.BrandKit.LogoDarkPng), "Službeni logo"));

        var analysis = await sv.Llm.CompleteAsync<BrandAnalysis>(new LlmRequest
        {
            Name = "02_analysis",
            Phase = Name,
            System = sv.Prompts.Get("system"),
            Context = PromptContext.Research(brief, research),
            Task = sv.Prompts.Render("analysis", new Dictionary<string, string>
            {
                ["brand"] = brief.BrandName,
                ["language"] = brief.Language,
            }),
            Images = images,
            Schema = SchemaGenerator.For<BrandAnalysis>(),
        }, ct);

        var unknown = UnknownEvidence(analysis, research);
        if (unknown.Count > 0) ctx.Log.Warn($"Analiza citira nepostojeće dokaze: {string.Join(", ", unknown)}");

        Json.Save(ResultPath(ctx), analysis);
        Files.WriteAtomic(Path.Combine(ctx.AnalysisDir, "brand_analysis.md"), Markdown(analysis, research, unknown));
        var verified = analysis.Sections.SelectMany(s => s.Claims).Count(c => c.Status == ClaimStatus.Verified);
        var assumed = analysis.Sections.SelectMany(s => s.Claims).Count(c => c.Status == ClaimStatus.Assumption);
        ctx.Log.Ok($"Analiza: {verified} provjerenih tvrdnji, {assumed} pretpostavki, {analysis.Palette.Count} boja u paleti.");
    }

    public static HashSet<string> KnownIds(ResearchResult r) =>
        r.Sources.Select(s => s.Id).Concat(r.Facts.Select(f => f.Id)).Concat(r.Assets.Select(a => a.Id)).Concat(r.Products.Select(p => p.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static List<string> UnknownEvidence(BrandAnalysis a, ResearchResult r)
    {
        var known = KnownIds(r);
        return a.Sections.SelectMany(s => s.Claims).SelectMany(c => c.Evidence)
            .Concat(a.Opportunities.SelectMany(o => o.Evidence))
            .Where(e => !known.Contains(e.Trim())).Distinct().ToList();
    }

    public static string Markdown(BrandAnalysis a, ResearchResult r, List<string> unknown)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Analiza brenda");
        sb.AppendLine();
        sb.AppendLine("Legenda: ✅ provjereno (uz ID dokaza iz `01_research/facts.md`) · ⚠️ pretpostavka (treba potvrditi)");
        sb.AppendLine();
        sb.AppendLine(a.Summary);
        sb.AppendLine();
        foreach (var s in a.Sections)
        {
            sb.AppendLine($"## {s.Title}");
            sb.AppendLine();
            foreach (var c in s.Claims)
                sb.AppendLine($"- {(c.Status == ClaimStatus.Verified ? "✅" : "⚠️")} {c.Text}{(c.Evidence.Count > 0 ? $" `[{string.Join(", ", c.Evidence)}]`" : "")}");
            sb.AppendLine();
        }
        sb.AppendLine("## Glas brenda");
        sb.AppendLine();
        sb.AppendLine($"- Obraćanje: **{a.Voice.AddressForm}**");
        sb.AppendLine($"- Osobine: {string.Join(", ", a.Voice.Traits)}");
        sb.AppendLine($"- Emojiji: {a.Voice.EmojiUsage}");
        sb.AppendLine($"- Brand hashtagovi: {string.Join(" ", a.Voice.BrandHashtags)}");
        sb.AppendLine($"- Struktura opisa: {a.Voice.CaptionStructure}");
        foreach (var p in a.Voice.ExamplePhrases) sb.AppendLine($"  - „{p}”");
        sb.AppendLine();
        sb.AppendLine("## Paleta");
        sb.AppendLine();
        foreach (var p in a.Palette) sb.AppendLine($"- `{p.Hex}` – {p.Role} ({p.Evidence})");
        sb.AppendLine();
        sb.AppendLine("## Da / Ne");
        sb.AppendLine();
        foreach (var d in a.Dos) sb.AppendLine($"- ✔ {d}");
        foreach (var d in a.Donts) sb.AppendLine($"- ✖ {d}");
        sb.AppendLine();
        sb.AppendLine("## Prilike");
        sb.AppendLine();
        foreach (var o in a.Opportunities) sb.AppendLine($"- **{o.Idea}** – {o.Rationale} `[{string.Join(", ", o.Evidence)}]`");
        sb.AppendLine();
        sb.AppendLine("## Nedostupni / djelomični izvori");
        sb.AppendLine();
        foreach (var u in a.UnavailableSources) sb.AppendLine($"- {u.Source}: {u.Reason} → {u.Impact}");
        if (unknown.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"> Upozorenje: citirani ID-evi koji ne postoje u istraživanju: {string.Join(", ", unknown)}");
        }
        return sb.ToString();
    }
}

/// <summary>Phase 3 – content plan (LLM): three posts with goal, format, concept and justification.</summary>
public sealed class PlanPhase : IPhase
{
    public string Name => "plan";
    public string Title => "Faza 3 · Plan sadržaja";
    public string Input => "brief + research + brand_analysis.json";
    public string Work => "Model predlaže tri objave: cilj, format, koncept, obrazloženje, proizvodi i činjenice na kojima se temelje, okvirni slajdovi i CTA.";
    public string Output => "03_plan/content_plan.json + content_plan.md";

    public static string ResultPath(RunContext ctx) => Path.Combine(ctx.PlanDir, "content_plan.json");
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { ResultPath(ctx) };

    public async Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.Load<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));

        var plan = await sv.Llm.CompleteAsync<ContentPlan>(new LlmRequest
        {
            Name = "03_plan",
            Phase = Name,
            System = sv.Prompts.Get("system"),
            Context = PromptContext.Research(brief, research) + "\n" + PromptContext.Analysis(analysis),
            Task = sv.Prompts.Render("plan", new Dictionary<string, string>
            {
                ["post_count"] = brief.PostCount.ToString(),
                ["image_capabilities"] = sv.Images.SupportsAiPhotos
                    ? $"AI photo backgrounds are available ({sv.Images.Name})."
                    : "No image model is configured: visuals are composed from the official product images, logo and brand colours (no AI photos).",
                ["video_capabilities"] = ReelRenderer.FfmpegAvailable(ctx.Config.Video)
                    ? "Reels are rendered as animated MP4 (kinetic typography + product animation, no footage, no people)."
                    : "Reels can only be delivered as frame sequences (no video encoder available).",
            }),
            Images = File.Exists(ResearchPhase.ProductSheetPath(ctx))
                ? new[] { new LlmImage(ResearchPhase.ProductSheetPath(ctx), "Kontaktna slika službenih fotografija proizvoda (ID-evi A*)") }
                : Array.Empty<LlmImage>(),
            Schema = SchemaGenerator.For<ContentPlan>(),
        }, ct);

        // sanity: numbering & references
        plan.Posts = plan.Posts.OrderBy(p => p.Number).Take(brief.PostCount).ToList();
        for (int i = 0; i < plan.Posts.Count; i++) plan.Posts[i].Number = i + 1;
        if (plan.Posts.Count < brief.PostCount)
            throw new InvalidDataException($"Plan sadrži {plan.Posts.Count} objava, a traženo je {brief.PostCount}.");
        var known = AnalysisPhase.KnownIds(research);
        var unknown = plan.Posts.SelectMany(p => p.FactIds.Concat(p.ProductIds)).Where(id => !known.Contains(id)).Distinct().ToList();
        if (unknown.Count > 0) ctx.Log.Warn($"Plan citira nepostojeće ID-eve: {string.Join(", ", unknown)}");

        Json.Save(ResultPath(ctx), plan);
        Files.WriteAtomic(Path.Combine(ctx.PlanDir, "content_plan.md"), Markdown(plan, research));
        ctx.Log.Ok("Plan: " + string.Join(" | ", plan.Posts.Select(p => $"{p.Number}. {p.Format} / {p.Goal}: {p.WorkingTitle}")));
    }

    public static string GoalHr(PostGoal g) => g switch
    {
        PostGoal.Education => "edukacija",
        PostGoal.Engagement => "angažman (komentari/reakcije)",
        PostGoal.ProductShowcase => "predstavljanje proizvoda",
        _ => "interes za kupnju",
    };

    public static string FormatHr(PostFormat f) => f switch
    {
        PostFormat.SingleImage => "slika",
        PostFormat.Carousel => "karusel",
        PostFormat.StorySequence => "story niz",
        _ => "reel (video)",
    };

    public static string Markdown(ContentPlan plan, ResearchResult r)
    {
        var sb = new StringBuilder("# Plan sadržaja\n\n");
        sb.AppendLine(plan.StrategyNote);
        sb.AppendLine();
        foreach (var p in plan.Posts)
        {
            sb.AppendLine($"## Objava {p.Number}: {p.WorkingTitle}");
            sb.AppendLine();
            sb.AppendLine($"- **Cilj:** {GoalHr(p.Goal)} · metrika: {p.PrimaryMetric}");
            sb.AppendLine($"- **Format:** {FormatHr(p.Format)}");
            sb.AppendLine($"- **Koncept:** {p.Concept}");
            sb.AppendLine($"- **Zašto odgovara brendu:** {p.WhyItFitsBrand} `[{string.Join(", ", p.Evidence)}]`");
            sb.AppendLine($"- **Proizvodi:** {string.Join(", ", p.ProductIds.Select(id => $"{id} {r.Products.FirstOrDefault(x => x.Id == id)?.Name}"))}");
            sb.AppendLine($"- **Činjenice:** {string.Join(", ", p.FactIds)}");
            sb.AppendLine($"- **CTA:** {p.Cta}");
            sb.AppendLine($"- **Rizik i zaštita:** {p.Risks}");
            sb.AppendLine();
            foreach (var o in p.Outline) sb.AppendLine($"  {o.Index}. *{o.Purpose}* – {o.Idea}");
            sb.AppendLine();
        }
        return sb.ToString();
    }
}

/// <summary>Phase 4 – production: LLM writes the final copy + art direction per post, code renders media.</summary>
public sealed class CreatePhase : IPhase
{
    public string Name => "create";
    public string Title => "Faza 4 · Izrada objava";
    public string Input => "content_plan.json + brand_analysis.json + činjenice + asseti (službene slike proizvoda, logo, font).";
    public string Work => "Za svaku objavu model piše konačne tekstove slajdova, opis, hashtagove, alt tekst i art direkciju (predložak, pozadina, slike proizvoda); kod renderira PNG slajdove (1080×1350 / 1080×1920) i MP4 sa zvukom za reel.";
    public string Output => "04_create/post_N/spec.json, slide_XX.png, reel.mp4, caption.txt, alt_text.txt, render_report.json";

    public IEnumerable<string> OutputFiles(RunContext ctx)
    {
        var plan = Json.TryLoad<ContentPlan>(PlanPhase.ResultPath(ctx));
        if (plan is null) return new[] { Path.Combine(ctx.CreateDir, "missing.json") };
        return plan.Posts.SelectMany(p => new[] { PostProducer.SpecPath(ctx, p.Number), PostProducer.ReportPath(ctx, p.Number) });
    }

    public async Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.Load<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));
        var plan = Json.Load<ContentPlan>(PlanPhase.ResultPath(ctx));
        var context = ProductionContext(brief, research, analysis, plan);

        using var producer = new PostProducer(ctx, research, analysis, sv.Images);
        foreach (var concept in plan.Posts)
        {
            var spec = await sv.Llm.CompleteAsync<PostSpec>(new LlmRequest
            {
                Name = $"04_create_post{concept.Number}",
                Phase = Name,
                System = sv.Prompts.Get("system"),
                Context = context,
                Task = ProductionTask(sv, ctx, concept),
                Images = ProductionImages(ctx, research, concept),
                Schema = SchemaGenerator.For<PostSpec>(),
            }, ct);

            PostProducer.Normalize(spec, concept, sv.Images.SupportsAiPhotos, ctx.Log);
            Json.Save(PostProducer.SpecPath(ctx, concept.Number), spec);
            Json.Save(PostProducer.CreateSpecPath(ctx, concept.Number), spec);
            var outcome = await producer.RenderAsync(spec, ct);
            ctx.Log.Ok($"Objava {concept.Number}: {outcome.SlidePaths.Count} slajd(ova){(outcome.VideoPath is not null ? " + reel.mp4" : "")}.");
        }
    }

    public static string ProductionContext(Brief brief, ResearchResult research, BrandAnalysis analysis, ContentPlan plan) =>
        PromptContext.Research(brief, research) + "\n" + PromptContext.Analysis(analysis) + "\n" + PromptContext.Plan(plan);

    public static string ProductionTask(PhaseServices sv, RunContext ctx, PostConcept concept) =>
        sv.Prompts.Render("production", new Dictionary<string, string>
        {
            ["post_number"] = concept.Number.ToString(),
            ["format"] = concept.Format.ToString(),
            ["template_catalog"] = SlideRenderer.TemplateCatalog(),
            ["image_capabilities"] = sv.Images.SupportsAiPhotos
                ? $"Background ai_photo is available ({sv.Images.Name}) – describe the photo in ai_background_prompt (English)."
                : "Background ai_photo is NOT available – use the procedural brand backgrounds only.",
            ["max_hashtags"] = ctx.Config.Instagram.MaxHashtags.ToString(),
            ["hook_chars"] = ctx.Config.Instagram.HookMaxChars.ToString(),
        });

    public static IReadOnlyList<LlmImage> ProductionImages(RunContext ctx, ResearchResult research, PostConcept concept)
    {
        var list = new List<LlmImage>();
        if (File.Exists(ResearchPhase.ProductSheetPath(ctx)))
            list.Add(new LlmImage(ResearchPhase.ProductSheetPath(ctx), "Kontaktna slika službenih fotografija proizvoda (ID-evi A*)"));
        return list;
    }
}
