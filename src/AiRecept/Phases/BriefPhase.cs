using AiRecept.Core;
using AiRecept.Models;

namespace AiRecept.Phases;

/// <summary>Phase 0 – brief &amp; inputs: validates the brief and copies every referenced file into the run.</summary>
public sealed class BriefPhase : IPhase
{
    public string Name => "brief";
    public string Title => "Faza 0 · Brif i ulazi";
    public string Input => "Odgovori interaktivnog brifinga ili brief.json + lokalne reference (logo, fotografije proizvoda, snimke Instagrama, bilješke).";
    public string Work => "Provjerava obavezna polja i URL-ove, kopira reference u mapu izvođenja.";
    public string Output => "00_brief/brief.json + 00_brief/inputs/*";

    public static string BriefPath(RunContext ctx) => Path.Combine(ctx.BriefDir, "brief.json");
    /// <summary>The original brief file chosen by the user (kept so the phase re-runs when it changes).</summary>
    public static string SourceBriefPath(RunContext ctx) => Path.Combine(ctx.BriefDir, "brief.source.json");

    public IEnumerable<string> ExtraInputs(RunContext ctx) => new[] { SourceBriefPath(ctx) };
    public IEnumerable<string> OutputFiles(RunContext ctx) => new[] { BriefPath(ctx) };

    public Task RunAsync(RunContext ctx, PhaseServices services, CancellationToken ct)
    {
        var src = SourceBriefPath(ctx);
        if (!File.Exists(src))
            throw new FileNotFoundException("Brif ne postoji. Pokrenite 'airecept new <run>' (interaktivno) ili 'airecept new <run> --brief putanja/brief.json'.");

        var brief = Json.Load<Brief>(src);
        var sourceDir = File.Exists(Path.Combine(ctx.BriefDir, "source_dir.txt"))
            ? Files.ReadText(Path.Combine(ctx.BriefDir, "source_dir.txt")).Trim()
            : ctx.BriefDir;
        if (!Path.IsPathRooted(sourceDir)) sourceDir = Path.GetFullPath(Path.Combine(ctx.RepoRoot, sourceDir));

        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(brief.BrandName)) errors.Add("brand_name je obavezan");
        if (!IsUrl(brief.WebsiteUrl)) errors.Add("website_url mora biti valjan http(s) URL");
        if (string.IsNullOrWhiteSpace(brief.InstagramHandle)) errors.Add("instagram_handle je obavezan");
        if (brief.ProductUrls.Count == 0) errors.Add("navedite barem jedan product_url (službena stranica proizvoda)");
        errors.AddRange(brief.ProductUrls.Where(u => !IsUrl(u)).Select(u => $"neispravan product_url: {u}"));
        if (brief.PostCount is < 1 or > 10) errors.Add("post_count mora biti 1–10");
        if (errors.Count > 0) throw new InvalidDataException("Brif nije valjan:\n - " + string.Join("\n - ", errors));

        brief.InstagramHandle = brief.InstagramHandle.Trim().TrimStart('@');

        // copy referenced inputs into the run (run folder becomes self-contained & reproducible)
        var inputsDir = Path.Combine(ctx.BriefDir, "inputs");
        Directory.CreateDirectory(inputsDir);
        foreach (var input in brief.Inputs)
        {
            var from = Path.IsPathRooted(input.Path) ? input.Path : Path.GetFullPath(Path.Combine(sourceDir, input.Path));
            if (!File.Exists(from))
            {
                ctx.Log.Warn($"Ulazna datoteka ne postoji i bit će preskočena: {input.Path}");
                continue;
            }
            var relUnderInputs = input.Path.Replace('\\', '/');
            var idx = relUnderInputs.IndexOf("inputs/", StringComparison.OrdinalIgnoreCase);
            relUnderInputs = idx >= 0 ? relUnderInputs[(idx + "inputs/".Length)..] : Path.GetFileName(from);
            var to = Path.Combine(inputsDir, relUnderInputs);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to, overwrite: true);
            input.Path = ctx.Rel(to);
        }

        Json.Save(BriefPath(ctx), brief);
        ctx.Log.Ok($"Brif: {brief.BrandName} (@{brief.InstagramHandle}), {brief.ProductUrls.Count} proizvoda, {brief.Inputs.Count} referenci.");
        return Task.CompletedTask;
    }

    private static bool IsUrl(string s) =>
        Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
}
