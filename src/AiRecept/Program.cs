using System.ComponentModel;
using System.Text;
using AiRecept.Config;
using AiRecept.Core;
using AiRecept.Images;
using AiRecept.Llm;
using AiRecept.Models;
using AiRecept.Phases;
using AiRecept.Prompts;
using AiRecept.Rendering;
using Spectre.Console;
using Spectre.Console.Cli;

Console.OutputEncoding = Encoding.UTF8;

var app = new CommandApp();
app.Configure(c =>
{
    c.SetApplicationName("airecept");
    c.AddCommand<NewCommand>("new").WithDescription("Faza 0: interaktivni brifing ili uvoz brief.json u novo izvođenje.");
    c.AddCommand<RunCommand>("run").WithDescription("Pokreće recept (nastavlja od zadnje spremljene faze).");
    c.AddCommand<StatusCommand>("status").WithDescription("Prikazuje stanje faza, vremena i LLM poziva.");
    c.AddCommand<RenderCommand>("render").WithDescription("Ponovno renderira objave iz spec.json (nakon ručne izmjene, bez LLM-a).");
    c.AddCommand<PhasesCommand>("phases").WithDescription("Opis faza: ulaz → rad → izlaz.");
    c.AddCommand<DoctorCommand>("doctor").WithDescription("Provjera okruženja (ključevi, ffmpeg, promptovi).");
});
return await app.RunAsync(args);

// ================================================================================================

internal static class Env
{
    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AiRecept.sln")) || Directory.Exists(Path.Combine(dir.FullName, "prompts")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    public static AppConfig Config(string repoRoot) => AppConfig.Load(repoRoot);

    public static string RunDir(string repoRoot, AppConfig cfg, string run) =>
        Path.IsPathRooted(run) || run.Contains('/') || run.Contains('\\')
            ? Path.GetFullPath(run)
            : Path.Combine(repoRoot, cfg.RunsDir, run);

    public static IReadOnlyList<IPhase> Phases()
    {
        var list = new List<IPhase> { new BriefPhase(), new ResearchPhase(), new AnalysisPhase(), new PlanPhase(), new CreatePhase(), new ReviewPhase() };
        list.Add(new DeliverPhase(list));
        return list;
    }

    public static ILlmProvider Llm(AppConfig cfg, RunContext ctx) => cfg.Llm.Provider.ToLowerInvariant() switch
    {
        "agent" or "claude-code" or "manual" => new AgentProvider(cfg.Llm, ctx.LlmDir),
        _ => new AnthropicProvider(cfg.Llm),
    };
}

internal class RunSettings : CommandSettings
{
    [CommandArgument(0, "<run>")]
    [Description("Naziv izvođenja (mapa u runs/) ili putanja.")]
    public string Run { get; set; } = "";
}

// ------------------------------------------------------------------------------------------------ new

internal sealed class NewCommand : AsyncCommand<NewCommand.Settings>
{
    public sealed class Settings : RunSettings
    {
        [CommandOption("--brief <PATH>")]
        [Description("Postojeći brief.json (preskače interaktivna pitanja).")]
        public string? Brief { get; set; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, Settings s, CancellationToken cancellationToken)
    {
        var root = Env.RepoRoot();
        var cfg = Env.Config(root);
        var ctx = new RunContext(Env.RunDir(root, cfg, s.Run), root, cfg);
        string sourceDir;
        Brief brief;
        if (!string.IsNullOrWhiteSpace(s.Brief))
        {
            var path = Path.GetFullPath(s.Brief);
            brief = Json.Load<Brief>(path);
            sourceDir = Path.GetDirectoryName(path)!;
        }
        else
        {
            brief = Briefing.Ask();
            sourceDir = Directory.GetCurrentDirectory();
        }
        Json.Save(BriefPhase.SourceBriefPath(ctx), brief);
        // store relative to the repository (portable, no local user paths in the run folder)
        var relSource = Path.GetRelativePath(root, sourceDir);
        Files.WriteAtomic(Path.Combine(ctx.BriefDir, "source_dir.txt"), relSource.StartsWith("..") ? sourceDir : relSource.Replace('\\', '/'));
        ctx.SaveState();
        AnsiConsole.MarkupLine($"[green]Brif spremljen[/] → {Markup.Escape(ctx.Rel(BriefPhase.SourceBriefPath(ctx)))}");
        AnsiConsole.MarkupLine($"Sljedeći korak: [bold]airecept run {Markup.Escape(s.Run)}[/]");
        return Task.FromResult(0);
    }
}

/// <summary>Short interactive briefing (Croatian) – asks for exactly what the assignment lists.</summary>
internal static class Briefing
{
    public static Brief Ask()
    {
        AnsiConsole.Write(new Rule("[orange1]AiRecept · brifing[/]"));
        var b = new Brief
        {
            BrandName = AnsiConsole.Ask<string>("Naziv [bold]brenda[/]:"),
            InstagramHandle = AnsiConsole.Ask<string>("Instagram profil (npr. [grey]@gymbeamhr[/]):").TrimStart('@'),
            WebsiteUrl = AnsiConsole.Ask<string>("Točna web-stranica / trgovina (URL):"),
            WhyThisBrand = AnsiConsole.Ask<string>("Zašto baš ovaj brend (1–2 rečenice):"),
        };
        AnsiConsole.MarkupLine("Poveznice [bold]proizvoda[/] koje želite promovirati (jedna po redu, prazan red za kraj):");
        while (true)
        {
            var url = AnsiConsole.Prompt(new TextPrompt<string>("  URL:").AllowEmpty());
            if (string.IsNullOrWhiteSpace(url)) break;
            b.ProductUrls.Add(url.Trim());
        }
        b.Audience = AnsiConsole.Ask<string>("Ciljana [bold]publika[/]:");
        b.Goals = AnsiConsole.Prompt(new MultiSelectionPrompt<string>()
            .Title("Ciljevi objava:")
            .AddChoices("edukacija (spremanja)", "više reakcija i komentara", "predstavljanje proizvoda", "interes za kupnju", "dijeljenja / doseg"));
        b.PreferredFormats = AnsiConsole.Prompt(new MultiSelectionPrompt<string>()
            .Title("Željeni formati ([grey]ništa = slobodan izbor[/]):").NotRequired()
            .AddChoices("slika", "karusel", "story", "reel"));
        b.Inspiration = AnsiConsole.Prompt(new TextPrompt<string>("Uzori i inspiracija (profili, poveznice):").AllowEmpty());
        b.Constraints = AnsiConsole.Prompt(new TextPrompt<string>("Ograničenja / pravila brenda:").AllowEmpty());
        b.CampaignContext = AnsiConsole.Prompt(new TextPrompt<string>("Kontekst kampanje / sezona:").AllowEmpty());
        b.PlannedPublishDate = AnsiConsole.Prompt(new TextPrompt<string>("Planirani datum objave (yyyy-MM-dd):").AllowEmpty());
        AnsiConsole.MarkupLine("Reference (logo, slike proizvoda, snimke Instagrama, JSON s Instagram opažanjima) – putanja po redu, prazno za kraj:");
        while (true)
        {
            var path = AnsiConsole.Prompt(new TextPrompt<string>("  Datoteka:").AllowEmpty());
            if (string.IsNullOrWhiteSpace(path)) break;
            var kind = AnsiConsole.Prompt(new SelectionPrompt<string>().Title("  Vrsta:")
                .AddChoices("product_photo", "logo", "instagram_screenshot", "instagram_observations", "reference"));
            b.Inputs.Add(new BriefInput { Path = path.Trim('"'), Kind = kind, Description = Path.GetFileName(path) });
        }
        return b;
    }
}

// ------------------------------------------------------------------------------------------------ run

internal sealed class RunCommand : AsyncCommand<RunCommand.Settings>
{
    public sealed class Settings : RunSettings
    {
        [CommandOption("--from <PHASE>")]
        [Description("Ponovno pokreni od ove faze (brief, research, analysis, plan, create, review, deliver).")]
        public string? From { get; set; }

        [CommandOption("--to <PHASE>")]
        [Description("Stani nakon ove faze.")]
        public string? To { get; set; }

        [CommandOption("--llm <PROVIDER>")]
        [Description("anthropic (API) | agent (Claude Code / chat bridge).")]
        public string? Llm { get; set; }

        [CommandOption("--model <MODEL>")]
        public string? Model { get; set; }

        [CommandOption("--images <PROVIDER>")]
        [Description("procedural | openai | gemini | manual")]
        public string? Images { get; set; }

        [CommandOption("--auto-approve")]
        [Description("Bez interaktivnog odobravanja (CI / agent način).")]
        public bool AutoApprove { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings s, CancellationToken cancellationToken)
    {
        var root = Env.RepoRoot();
        var cfg = Env.Config(root);
        if (s.Llm is not null) cfg.Llm.Provider = s.Llm;
        if (s.Model is not null) cfg.Llm.Model = s.Model;
        if (s.Images is not null) cfg.Images.Provider = s.Images;

        var ctx = new RunContext(Env.RunDir(root, cfg, s.Run), root, cfg)
        {
            AutoApprove = s.AutoApprove,
            Interactive = !Console.IsInputRedirected && Environment.UserInteractive && !s.AutoApprove,
        };
        var prompts = new PromptLibrary(PromptLibrary.Locate(cfg, root));
        prompts.Snapshot(Path.Combine(ctx.RunDir, "prompts_snapshot"));

        ILlmProvider provider;
        try { provider = Env.Llm(cfg, ctx); }
        catch (InvalidOperationException ex)
        {
            ctx.Log.Error(ex.Message);
            return 1;
        }

        ctx.State.Settings["llm.provider"] = provider.Name;
        ctx.State.Settings["llm.model"] = provider.Model;
        ctx.State.Settings["llm.effort"] = cfg.Llm.Effort;
        ctx.State.Settings["images.provider"] = cfg.Images.Provider;
        ctx.SaveState();

        var services = new PhaseServices
        {
            Llm = new LlmGateway(ctx, provider),
            Prompts = prompts,
            Images = ImageGeneratorFactory.Create(cfg.Images),
        };
        AnsiConsole.Write(new Rule($"[orange1]AiRecept · {Markup.Escape(ctx.RunId)}[/] · LLM: {Markup.Escape(provider.Name)} ({Markup.Escape(provider.Model)}) · slike: {Markup.Escape(services.Images.Name)}"));

        var outcome = await new Pipeline(ctx, services, Env.Phases()).RunAsync(s.From, s.To, cancellationToken);
        StatusCommand.Print(ctx);
        return outcome switch
        {
            PipelineOutcome.Completed => 0,
            PipelineOutcome.WaitingForAgent => 2,
            _ => 1,
        };
    }
}

// ------------------------------------------------------------------------------------------------ status / phases / doctor / render

internal sealed class StatusCommand : Command<RunSettings>
{
    public override int Execute(CommandContext context, RunSettings s, CancellationToken cancellationToken)
    {
        var root = Env.RepoRoot();
        var cfg = Env.Config(root);
        Print(new RunContext(Env.RunDir(root, cfg, s.Run), root, cfg));
        return 0;
    }

    public static void Print(RunContext ctx)
    {
        var t = new Table().Border(TableBorder.Rounded).Title($"Izvođenje {Markup.Escape(ctx.RunId)}");
        t.AddColumns("Faza", "Status", "Trajanje", "Čekanje modela", "Pokretanja", "Napomena");
        foreach (var p in ctx.State.Phases)
        {
            var color = p.Status switch { PhaseStatus.Done => "green", PhaseStatus.Failed => "red", PhaseStatus.Waiting => "yellow", PhaseStatus.Running => "blue", _ => "grey" };
            t.AddRow(p.Name, $"[{color}]{p.Status}[/]", $"{p.DurationMs / 1000.0:0.0} s", $"{p.WaitMs / 1000.0:0.0} s", p.Executions.ToString(), Markup.Escape(p.Message));
        }
        AnsiConsole.Write(t);
        if (ctx.State.LlmCalls.Count > 0)
        {
            var l = new Table().Border(TableBorder.Simple);
            l.AddColumns("LLM poziv", "Provider", "Status", "In", "Out", "Cache", "s");
            foreach (var c in ctx.State.LlmCalls.Where(c => c.Status != "superseded"))
                l.AddRow(c.Name, Markup.Escape(c.Provider), c.Status, c.InputTokens.ToString(), c.OutputTokens.ToString(), c.CacheReadTokens.ToString(), (c.DurationMs / 1000.0).ToString("0.0"));
            AnsiConsole.Write(l);
        }
    }
}

internal sealed class PhasesCommand : Command
{
    public override int Execute(CommandContext context, CancellationToken cancellationToken)
    {
        var t = new Table().Border(TableBorder.Rounded);
        t.AddColumns("Faza", "Ulaz", "Što radi", "Izlaz");
        foreach (var p in Env.Phases()) t.AddRow(Markup.Escape(p.Title), Markup.Escape(p.Input), Markup.Escape(p.Work), Markup.Escape(p.Output));
        AnsiConsole.Write(t);
        return 0;
    }
}

internal sealed class DoctorCommand : Command
{
    public override int Execute(CommandContext context, CancellationToken cancellationToken)
    {
        var root = Env.RepoRoot();
        var cfg = Env.Config(root);
        void Row(string name, bool ok, string note) => AnsiConsole.MarkupLine($"{(ok ? "[green]✔[/]" : "[yellow]•[/]")} {Markup.Escape(name)} – {Markup.Escape(note)}");
        Row(".NET", true, Environment.Version.ToString());
        Row("ANTHROPIC_API_KEY", !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")), "potreban za --llm anthropic (inače koristite --llm agent)");
        Row("OPENAI_API_KEY", !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OPENAI_API_KEY")), "opcionalno, za --images openai");
        Row("GEMINI_API_KEY", !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEMINI_API_KEY")), "opcionalno, za --images gemini");
        Row("ffmpeg", ReelRenderer.FfmpegAvailable(cfg.Video), "potreban za MP4 reel (slika i zvuk)");
        try { Row("prompts", true, PromptLibrary.Locate(cfg, root)); }
        catch (Exception ex) { Row("prompts", false, ex.Message); }
        Row("konfiguracija", true, $"LLM {cfg.Llm.Provider}/{cfg.Llm.Model} (effort {cfg.Llm.Effort}), slike {cfg.Images.Provider}");
        return 0;
    }
}

internal sealed class RenderCommand : AsyncCommand<RenderCommand.Settings>
{
    public sealed class Settings : RunSettings
    {
        [CommandOption("--post <N>")]
        public int? Post { get; set; }

        [CommandOption("--spec <FILE>")]
        [Description("Renderiraj proizvoljnu spec.json datoteku (npr. za pregled predložaka) u --out mapu.")]
        public string? Spec { get; set; }

        [CommandOption("--out <DIR>")]
        public string? Out { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings s, CancellationToken cancellationToken)
    {
        var root = Env.RepoRoot();
        var cfg = Env.Config(root);
        var ctx = new RunContext(Env.RunDir(root, cfg, s.Run), root, cfg);
        var research = Json.Load<ResearchResult>(ResearchPhase.ResultPath(ctx));
        var analysis = Json.TryLoad<BrandAnalysis>(AnalysisPhase.ResultPath(ctx));

        if (s.Spec is not null)
        {
            // standalone render of any spec (template gallery / design iteration) – does not touch the run's posts
            var spec = Json.Load<PostSpec>(Path.GetFullPath(s.Spec));
            var outDir = Path.GetFullPath(s.Out ?? Path.Combine(ctx.RunDir, "_preview"));
            Directory.CreateDirectory(outDir);
            using var brand = RenderBrand.Create(ctx, research, analysis);
            using var assets = new AssetLibrary(ctx, research);
            var renderer = new SlideRenderer(brand, assets);
            foreach (var slide in spec.Slides)
            {
                var rep = renderer.RenderStatic(spec, slide, Path.Combine(outDir, $"post{spec.PostNumber}_slide_{slide.Index:00}.png"), null);
                foreach (var t in rep.Texts.Where(t => t.Contrast < t.Required || t.Overflow || t.OutsideSafeZone))
                    ctx.Log.Warn($"slajd {slide.Index} {t.Field}: kontrast {t.Contrast}/{t.Required}, overflow={t.Overflow}, izvan zone={t.OutsideSafeZone} box=[{string.Join(", ", t.Box.Select(b => b.ToString("0")))}] size={t.FontSize:0}");
            }
            if (spec.Format == PostFormat.Reel)
                await ReelRenderer.RenderAsync(renderer, spec, Array.Empty<SkiaSharp.SKImage?>(), Path.Combine(outDir, $"post{spec.PostNumber}_reel.mp4"), cfg.Video, ctx.Log, cancellationToken);
            ctx.Log.Ok($"Renderirano u {outDir}");
            return 0;
        }

        var plan = Json.Load<ContentPlan>(PlanPhase.ResultPath(ctx));
        using var producer = new PostProducer(ctx, research, analysis, ImageGeneratorFactory.Create(cfg.Images));
        foreach (var concept in plan.Posts.Where(p => s.Post is null || p.Number == s.Post))
        {
            var spec = Json.Load<PostSpec>(PostProducer.SpecPath(ctx, concept.Number));
            var outcome = await producer.RenderAsync(spec, cancellationToken);
            ctx.Log.Ok($"Objava {concept.Number}: {outcome.SlidePaths.Count} slajd(ova) renderirano{(outcome.VideoPath is not null ? " + reel.mp4" : "")}.");
        }
        AnsiConsole.MarkupLine("[grey]Napomena: nakon ručne izmjene pokrenite 'airecept run <run> --from review' za ponovnu provjeru.[/]");
        return 0;
    }
}
