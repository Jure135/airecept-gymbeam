using System.Text;
using AiRecept.Audio;
using AiRecept.Core;
using AiRecept.Llm;
using AiRecept.Models;
using AiRecept.Rendering;
using AiRecept.Review;
using Spectre.Console;

namespace AiRecept.Phases;

public sealed class HumanFeedback
{
    public int Post { get; set; }
    public string Feedback { get; set; } = "";
    public string Author { get; set; } = "";
    public bool Applied { get; set; }
    public string AppliedAt { get; set; } = "";
}

public sealed class ReviewIteration
{
    public int Round { get; set; }
    public List<CheckIssue> DeterministicIssues { get; set; } = new();
    public ReviewScores Scores { get; set; } = new();
    public List<ReviewIssue> ModelIssues { get; set; } = new();
    public bool ModelApproved { get; set; }
    public bool SpecChanged { get; set; }
    public string Summary { get; set; } = "";
}

public sealed class PostReviewLog
{
    public int PostNumber { get; set; }
    public List<ReviewIteration> Iterations { get; set; } = new();
    public List<string> HumanRevisions { get; set; } = new();
    public CheckResult FinalChecks { get; set; } = new();
    public List<CheckIssue> FinalRenderIssues { get; set; } = new();
    public List<CheckIssue> FinalPlatformIssues { get; set; } = new();
    /// <summary>Measured sound of the finished reel (empty for posts without video).</summary>
    public string Audio { get; set; } = "";
    public string Approval { get; set; } = "";
}

public sealed class ReviewReport
{
    public DateTimeOffset ReviewedAt { get; set; }
    public List<PostReviewLog> Posts { get; set; } = new();
}

/// <summary>
/// Phase 5 – verification &amp; refinement. Per post: deterministic checks (fact guard, Instagram rules,
/// contrast/overflow/safe zones) → vision review by the model (scores, issues, corrected spec) → re-render →
/// re-check (max N rounds) → human feedback / approval → final reel with a measured soundtrack. Everything is
/// logged for later learning.
/// </summary>
public sealed class ReviewPhase : IPhase
{
    public string Name => "review";
    public string Title => "Faza 5 · Provjera i dorada";
    public string Input => "spec.json + renderirani slajdovi + činjenice + analiza; opcionalno 05_review/human_feedback.json";
    public string Work => "Kod provjerava brojeve/cijene naspram činjenica, pravila Instagrama, kontrast, prelijevanje teksta i sigurne zone; model vizualno ocjenjuje slajdove i vraća ispravljenu specifikaciju; ponovno renderiranje; ljudsko odobrenje ili komentar; završni reel i mjerenje njegova zvuka.";
    public string Output => "05_review/review.json + review.md (ocjene, problemi, popravci, odobrenja)";

    public static string ResultPath(RunContext ctx) => Path.Combine(ctx.ReviewDir, "review.json");
    public static string FeedbackPath(RunContext ctx) => Path.Combine(ctx.ReviewDir, "human_feedback.json");

    public IEnumerable<string> ExtraInputs(RunContext ctx) => new[] { FeedbackPath(ctx) };
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { ResultPath(ctx) };

    public async Task RunAsync(RunContext ctx, PhaseServices sv, CancellationToken ct)
    {
        var brief = Json.Load<Brief>(BriefPhase.BriefPath(ctx));
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.Load<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));
        var plan = Json.Load<ContentPlan>(PlanPhase.ResultPath(ctx));
        var context = CreatePhase.ProductionContext(brief, research, analysis, plan);
        var feedback = Json.TryLoad<List<HumanFeedback>>(FeedbackPath(ctx)) ?? new List<HumanFeedback>();
        var report = new ReviewReport { ReviewedAt = DateTimeOffset.Now };
        var cfg = ctx.Config.Review;

        using var producer = new PostProducer(ctx, research, analysis, sv.Images);
        foreach (var concept in plan.Posts)
        {
            var n = concept.Number;
            // Always restart from the create-phase spec: the review loop rewrites spec.json and the slides, so a
            // resumed run must replay the same rounds (cached answers) instead of starting from a revised state.
            var createSpec = PostProducer.CreateSpecPath(ctx, n);
            if (!File.Exists(createSpec)) File.Copy(PostProducer.SpecPath(ctx, n), createSpec);
            var spec = Json.Load<PostSpec>(createSpec);
            Json.Save(PostProducer.SpecPath(ctx, n), spec);
            var reports = (await producer.RenderAsync(spec, ct, withVideo: false)).Reports;
            var log = new PostReviewLog { PostNumber = n };

            for (int round = 1; round <= Math.Max(1, cfg.MaxIterations); round++)
            {
                var issues = AllIssues(ctx, spec, reports, research, brief, out _);
                var review = await sv.Llm.CompleteAsync<PostReview>(new LlmRequest
                {
                    Name = $"05_review_post{n}_r{round}",
                    Phase = Name,
                    System = sv.Prompts.Get("system"),
                    Context = context,
                    Task = sv.Prompts.Render("review", new Dictionary<string, string>
                    {
                        ["post_number"] = n.ToString(),
                        ["round"] = round.ToString(),
                        ["spec_json"] = Json.Serialize(spec),
                        ["checks"] = FormatIssues(issues),
                        ["template_catalog"] = SlideRenderer.TemplateCatalog(),
                        ["max_hashtags"] = ctx.Config.Instagram.MaxHashtags.ToString(),
                    }),
                    Images = ReviewImages(ctx, n, spec),
                    Schema = SchemaGenerator.For<PostReview>(),
                }, ct);

                var changed = review.SpecChanged && Json.Serialize(review.RevisedSpec, false) != Json.Serialize(spec, false);
                log.Iterations.Add(new ReviewIteration
                {
                    Round = round,
                    DeterministicIssues = issues,
                    Scores = review.Scores,
                    ModelIssues = review.Issues,
                    ModelApproved = review.Approved,
                    SpecChanged = changed,
                    Summary = review.Summary,
                });
                ctx.Log.Info($"Objava {n}, krug {round}: ocjene brend {review.Scores.BrandConsistency}/čitljivost {review.Scores.Legibility}/proizvod {review.Scores.ProductAccuracy}/tekst {review.Scores.CopyQuality}/cilj {review.Scores.GoalFit}; " +
                             $"{issues.Count} automatskih nalaza, {review.Issues.Count} nalaza modela{(changed ? " → dorada" : "")}.");

                if (!changed) break;
                File.Copy(PostProducer.SpecPath(ctx, n), Path.Combine(PostProducer.PostDir(ctx, n), $"spec.r{round - 1}.json"), overwrite: true);
                spec = review.RevisedSpec;
                PostProducer.Normalize(spec, concept, sv.Images.SupportsAiPhotos, ctx.Log);
                Json.Save(PostProducer.SpecPath(ctx, n), spec);
                reports = (await producer.RenderAsync(spec, ct, withVideo: false)).Reports;
            }

            // human feedback provided as a file (works in non-interactive runs too)
            int k = 0;
            foreach (var fb in feedback.Where(f => f.Post == n && !f.Applied))
            {
                k++;
                spec = await ReviseAsync(ctx, sv, context, concept, spec, fb.Feedback, $"05_human_post{n}_{k}", ct);
                reports = (await producer.RenderAsync(spec, ct, withVideo: false)).Reports;
                fb.Applied = true;
                fb.AppliedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm");
                log.HumanRevisions.Add($"{fb.Author}: {fb.Feedback}");
            }

            FinalizeChecks(ctx, log, spec, reports, research, brief);
            report.Posts.Add(log);
        }

        // interactive approval gate
        if (ctx.Interactive && !ctx.AutoApprove && cfg.RequireHumanApproval)
            await InteractiveApprovalAsync(ctx, sv, context, plan, report, feedback, research, brief, producer, ct);

        // final media: review rounds render PNGs only; reels get their MP4 once, from the approved spec
        foreach (var concept in plan.Posts.Where(p => p.Format == PostFormat.Reel))
        {
            var video = (await producer.RenderAsync(Json.Load<PostSpec>(PostProducer.SpecPath(ctx, concept.Number)), ct)).VideoPath;
            if (video is null) continue;
            var log = report.Posts.First(p => p.PostNumber == concept.Number);
            var sound = await AudioProbe.MeasureAsync(video, ctx.Config.Video, ct);
            log.Audio = sound.HasAudio ? sound.Summary : "";
            log.FinalRenderIssues.AddRange(AudioProbe.Check(sound, ctx.Config.Video));
            ctx.Log.Info($"Objava {concept.Number}, zvuk reela: {sound.Summary}.");
        }

        foreach (var p in report.Posts)
        {
            var passed = p.FinalChecks.Passed && p.FinalRenderIssues.All(i => i.Severity is "minor") && p.FinalPlatformIssues.All(i => i.Severity is "minor");
            if (!passed) p.Approval = $"TREBA PAŽNJU: ostali su nalazi (vidi review.md){(p.Approval.Length > 0 ? $"; prije toga: {p.Approval}" : "")}";
            else if (p.Approval.Length == 0) p.Approval = "automatski: sve provjere prošle (neinteraktivno izvođenje – ljudsko odobrenje preko human_feedback.json)";
        }

        if (feedback.Count > 0) Json.Save(FeedbackPath(ctx), feedback);
        Json.Save(ResultPath(ctx), report);
        Files.WriteAtomic(Path.Combine(ctx.ReviewDir, "review.md"), Markdown(report));
    }

    private static List<CheckIssue> AllIssues(RunContext ctx, PostSpec spec, List<SlideReport> reports, ResearchResult research, Brief brief, out CheckResult facts)
    {
        facts = FactGuard.Check(spec, research, brief, ctx.Config.Review);
        var issues = new List<CheckIssue>(facts.Issues);
        issues.AddRange(PostRules.Instagram(spec, ctx.Config.Instagram));
        issues.AddRange(PostRules.Render(reports));
        return issues;
    }

    private static void FinalizeChecks(RunContext ctx, PostReviewLog log, PostSpec spec, List<SlideReport> reports, ResearchResult research, Brief brief)
    {
        log.FinalChecks = FactGuard.Check(spec, research, brief, ctx.Config.Review);
        log.FinalPlatformIssues = PostRules.Instagram(spec, ctx.Config.Instagram);
        log.FinalRenderIssues = PostRules.Render(reports);
    }

    private static async Task<PostSpec> ReviseAsync(RunContext ctx, PhaseServices sv, string context, PostConcept concept, PostSpec spec,
        string feedback, string name, CancellationToken ct)
    {
        var revised = await sv.Llm.CompleteAsync<PostSpec>(new LlmRequest
        {
            Name = name,
            Phase = "review",
            System = sv.Prompts.Get("system"),
            Context = context,
            Task = sv.Prompts.Render("revision", new Dictionary<string, string>
            {
                ["post_number"] = concept.Number.ToString(),
                ["feedback"] = feedback,
                ["spec_json"] = Json.Serialize(spec),
                ["template_catalog"] = SlideRenderer.TemplateCatalog(),
            }),
            Images = ReviewImages(ctx, concept.Number, spec),
            Schema = SchemaGenerator.For<PostSpec>(),
        }, ct);
        File.Copy(PostProducer.SpecPath(ctx, concept.Number), Path.Combine(PostProducer.PostDir(ctx, concept.Number), $"spec.before-{name}.json"), overwrite: true);
        PostProducer.Normalize(revised, concept, sv.Images.SupportsAiPhotos, ctx.Log);
        Json.Save(PostProducer.SpecPath(ctx, concept.Number), revised);
        return revised;
    }

    private async Task InteractiveApprovalAsync(RunContext ctx, PhaseServices sv, string context, ContentPlan plan, ReviewReport report,
        List<HumanFeedback> feedback, ResearchResult research, Brief brief, PostProducer producer, CancellationToken ct)
    {
        foreach (var concept in plan.Posts)
        {
            var log = report.Posts.First(p => p.PostNumber == concept.Number);
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                var spec = Json.Load<PostSpec>(PostProducer.SpecPath(ctx, concept.Number));
                var last = log.Iterations.LastOrDefault();
                AnsiConsole.Write(new Rule($"[orange1]Objava {concept.Number}: {Markup.Escape(concept.WorkingTitle)}[/]"));
                AnsiConsole.MarkupLine($"Format: {PlanPhase.FormatHr(concept.Format)} · cilj: {PlanPhase.GoalHr(concept.Goal)} · slajdovi: {Markup.Escape(ctx.Rel(PostProducer.PostDir(ctx, concept.Number)))}");
                if (last is not null)
                    AnsiConsole.MarkupLine($"Ocjene modela: brend {last.Scores.BrandConsistency}, čitljivost {last.Scores.Legibility}, proizvod {last.Scores.ProductAccuracy}, tekst {last.Scores.CopyQuality}, cilj {last.Scores.GoalFit}");
                var open = log.FinalChecks.Issues.Concat(log.FinalRenderIssues).Concat(log.FinalPlatformIssues).ToList();
                foreach (var i in open) AnsiConsole.MarkupLine($" [yellow]•[/] {Markup.Escape($"[{i.Severity}] {i.Message}")}");
                AnsiConsole.MarkupLine("[grey]Opis objave:[/]");
                AnsiConsole.WriteLine(PostProducer.CaptionWithHashtags(spec));

                var choice = AnsiConsole.Prompt(new SelectionPrompt<string>().Title("Odobriti objavu?").AddChoices("Odobri", "Zatraži izmjenu"));
                if (choice == "Odobri")
                {
                    log.Approval = $"odobrio čovjek (interaktivno) {DateTimeOffset.Now:yyyy-MM-dd HH:mm}";
                    break;
                }
                var text = AnsiConsole.Ask<string>("Što treba promijeniti?");
                var fb = new HumanFeedback { Post = concept.Number, Feedback = text, Author = Environment.UserName, Applied = true, AppliedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm") };
                feedback.Add(fb);
                spec = await ReviseAsync(ctx, sv, context, concept, spec, text, $"05_human_post{concept.Number}_i{feedback.Count}", ct);
                var reports = (await producer.RenderAsync(spec, ct, withVideo: false)).Reports;
                log.HumanRevisions.Add($"{fb.Author}: {text}");
                FinalizeChecks(ctx, log, spec, reports, research, brief);
            }
            if (string.IsNullOrEmpty(log.Approval)) log.Approval = "nije odobreno nakon 3 pokušaja – potrebna ručna dorada";
        }
    }

    public static IReadOnlyList<LlmImage> ReviewImages(RunContext ctx, int n, PostSpec spec)
    {
        var list = spec.Slides
            .Select(s => Path.Combine(PostProducer.PostDir(ctx, n), $"slide_{s.Index:00}.png"))
            .Where(File.Exists)
            .Select((p, i) => new LlmImage(p, $"Objava {n} – renderirani slajd {i + 1}"))
            .ToList();
        if (File.Exists(ResearchPhase.ProductSheetPath(ctx)))
            list.Add(new LlmImage(ResearchPhase.ProductSheetPath(ctx), "Službene fotografije proizvoda za usporedbu točnosti (ID-evi A*)"));
        return list;
    }

    public static string FormatIssues(List<CheckIssue> issues) =>
        issues.Count == 0
            ? "No deterministic issues found (all numbers verified, platform rules OK, contrast/overflow/safe zones OK)."
            : string.Join("\n", issues.Select(i => $"- [{i.Severity}] {i.Check}{(i.Slide > 0 ? $" (slide {i.Slide})" : "")}: {i.Message}"));

    public static string Markdown(ReviewReport report)
    {
        var sb = new StringBuilder("# Provjera i dorada\n\n");
        foreach (var p in report.Posts)
        {
            sb.AppendLine($"## Objava {p.PostNumber}");
            sb.AppendLine();
            foreach (var it in p.Iterations)
            {
                sb.AppendLine($"### Krug {it.Round}{(it.SpecChanged ? " → specifikacija dorađena i ponovno renderirana" : "")}");
                sb.AppendLine();
                sb.AppendLine($"Ocjene modela (1–10): brend **{it.Scores.BrandConsistency}**, čitljivost **{it.Scores.Legibility}**, točnost proizvoda **{it.Scores.ProductAccuracy}**, tekst **{it.Scores.CopyQuality}**, cilj **{it.Scores.GoalFit}** · odobreno: {(it.ModelApproved ? "da" : "ne")}");
                sb.AppendLine();
                sb.AppendLine($"> {it.Summary}");
                sb.AppendLine();
                if (it.DeterministicIssues.Count > 0)
                {
                    sb.AppendLine("Automatske provjere (kod):");
                    foreach (var i in it.DeterministicIssues) sb.AppendLine($"- [{i.Severity}] {i.Check}{(i.Slide > 0 ? $" · slajd {i.Slide}" : "")}: {i.Message}");
                    sb.AppendLine();
                }
                if (it.ModelIssues.Count > 0)
                {
                    sb.AppendLine("Nalazi modela:");
                    foreach (var i in it.ModelIssues) sb.AppendLine($"- [{i.Severity}] {i.Category} · slajd {i.Slide}: {i.Description} → {i.Fix} {(i.Fixed ? "✅" : "⏳")}");
                    sb.AppendLine();
                }
            }
            if (p.HumanRevisions.Count > 0)
            {
                sb.AppendLine("Ljudske dorade:");
                foreach (var h in p.HumanRevisions) sb.AppendLine($"- {h}");
                sb.AppendLine();
            }
            var open = p.FinalChecks.Issues.Concat(p.FinalPlatformIssues).Concat(p.FinalRenderIssues).ToList();
            sb.AppendLine($"**Završne automatske provjere:** {(open.Count == 0 ? "sve prošle ✅" : $"{open.Count} nalaza")}");
            foreach (var i in open) sb.AppendLine($"- [{i.Severity}] {i.Message}");
            sb.AppendLine($"- Provjereni brojevi: {(p.FinalChecks.VerifiedNumbers.Count == 0 ? "—" : string.Join(", ", p.FinalChecks.VerifiedNumbers))}");
            if (p.FinalChecks.StructuralNumbers.Count > 0) sb.AppendLine($"- Strukturni brojevi (redni brojevi/datumi): {string.Join(", ", p.FinalChecks.StructuralNumbers)}");
            if (p.Audio.Length > 0) sb.AppendLine($"- Zvuk reela (izmjereno u gotovom MP4-u): {p.Audio}");
            sb.AppendLine($"- **Odobrenje:** {p.Approval}");
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
