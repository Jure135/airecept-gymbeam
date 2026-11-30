using System.Diagnostics;
using AiRecept.Core;
using AiRecept.Images;
using AiRecept.Models;
using AiRecept.Rendering;
using SkiaSharp;

namespace AiRecept.Phases;

public sealed class RenderOutcome
{
    public List<string> SlidePaths { get; } = new();
    public string? VideoPath { get; set; }
    public List<SlideReport> Reports { get; } = new();
}

/// <summary>Renders a PostSpec into final media (used by the create phase and again after every revision).</summary>
public sealed class PostProducer : IDisposable
{
    private readonly RunContext _ctx;
    private readonly IImageGenerator _images;
    private readonly RenderBrand _brand;
    private readonly AssetLibrary _assets;
    private readonly SlideRenderer _renderer;

    public PostProducer(RunContext ctx, ResearchResult research, BrandAnalysis? analysis, IImageGenerator images)
    {
        _ctx = ctx;
        _images = images;
        _brand = RenderBrand.Create(ctx, research, analysis);
        _assets = new AssetLibrary(ctx, research);
        _renderer = new SlideRenderer(_brand, _assets);
        if (!_brand.Fonts.UsingBrandFont) ctx.Log.Warn($"Brand font nije dostupan – koristi se sistemski font '{_brand.Fonts.FamilyName}'.");
    }

    public static string PostDir(RunContext ctx, int n) => ctx.Dir(Path.Combine("04_create", $"post_{n}"));
    public static string SlidePath(RunContext ctx, int n, int slide) => Path.Combine(PostDir(ctx, n), $"slide_{slide:00}.png");
    public static string VideoPath(RunContext ctx, int n) => Path.Combine(PostDir(ctx, n), "reel.mp4");
    public static string SpecPath(RunContext ctx, int n) => Path.Combine(PostDir(ctx, n), "spec.json");
    /// <summary>The spec exactly as produced by the create phase (review always restarts from it → resumable).</summary>
    public static string CreateSpecPath(RunContext ctx, int n) => Path.Combine(PostDir(ctx, n), "spec.create.json");
    public static string ReportPath(RunContext ctx, int n) => Path.Combine(PostDir(ctx, n), "render_report.json");

    public static void Normalize(PostSpec spec, PostConcept concept, bool aiPhotosAvailable, Logger log)
    {
        spec.PostNumber = concept.Number;
        if (spec.Format != concept.Format)
        {
            log.Warn($"Objava {concept.Number}: format iz specifikacije ({spec.Format}) zamijenjen formatom iz plana ({concept.Format}).");
            spec.Format = concept.Format;
        }
        if (spec.Format == PostFormat.SingleImage && spec.Slides.Count > 1)
        {
            log.Warn($"Objava {concept.Number}: single_image smije imati 1 slajd – zadržan je prvi.");
            spec.Slides = spec.Slides.Take(1).ToList();
        }
        for (int i = 0; i < spec.Slides.Count; i++)
        {
            var s = spec.Slides[i];
            s.Index = i + 1;
            if (s.Background == BackgroundStyle.AiPhoto && !aiPhotosAvailable)
            {
                s.Background = BackgroundStyle.BrandGradient;
                log.Info($"Objava {concept.Number}, slajd {s.Index}: ai_photo nije dostupan (Images:Provider) → brand_gradient.");
            }
            if (SlideRenderer.IsVertical(spec.Format) && s.DurationSeconds is < 1.5 or > 8) s.DurationSeconds = 3.2;
            if (!SlideRenderer.IsVertical(spec.Format)) s.DurationSeconds = 0;
        }
        spec.Hashtags = spec.Hashtags
            .Select(h => "#" + h.Trim().TrimStart('#').Replace(" ", ""))
            .Where(h => h.Length > 1)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <param name="withVideo">false = PNG slides only (fast; used for intermediate review renders).</param>
    public async Task<RenderOutcome> RenderAsync(PostSpec spec, CancellationToken ct, bool withVideo = true)
    {
        var dir = PostDir(_ctx, spec.PostNumber);
        foreach (var old in Directory.GetFiles(dir, "slide_*.png")) File.Delete(old);
        var outcome = new RenderOutcome();
        var aspect = SlideRenderer.IsVertical(spec.Format) ? "9:16" : "4:5";

        // 1) optional AI photo backgrounds (never products/logos/text)
        var aiBgs = new List<SKImage?>();
        foreach (var s in spec.Slides)
        {
            SKImage? img = null;
            if (s.Background == BackgroundStyle.AiPhoto && _images.SupportsAiPhotos && !string.IsNullOrWhiteSpace(s.AiBackgroundPrompt))
            {
                var bgPath = Path.Combine(dir, $"bg_slide_{s.Index:00}_{Hashing.Short(Hashing.Sha256(s.AiBackgroundPrompt))}.png");
                var sw = Stopwatch.StartNew();
                var path = await _images.GenerateBackgroundAsync(s.AiBackgroundPrompt, aspect, bgPath, ct);
                _ctx.RecordGeneration($"post{spec.PostNumber} bg{s.Index}", "image_api", _images.Name, sw.ElapsedMilliseconds);
                if (path is not null)
                {
                    using var bmp = ImageOps.Load(path);
                    img = SKImage.FromBitmap(bmp);
                }
            }
            aiBgs.Add(img);
        }

        // 2) static slides (PNG) + QA report
        var renderSw = Stopwatch.StartNew();
        for (int i = 0; i < spec.Slides.Count; i++)
        {
            var s = spec.Slides[i];
            var path = Path.Combine(dir, $"slide_{s.Index:00}.png");
            outcome.Reports.Add(_renderer.RenderStatic(spec, s, path, aiBgs[i]));
            outcome.SlidePaths.Add(path);
        }
        _ctx.RecordGeneration($"post{spec.PostNumber} slides", "render", "skia", renderSw.ElapsedMilliseconds);

        // 3) reel → MP4
        if (spec.Format == PostFormat.Reel && withVideo)
        {
            var video = Path.Combine(dir, "reel.mp4");
            var vsw = Stopwatch.StartNew();
            if (await ReelRenderer.RenderAsync(_renderer, spec, aiBgs, video, _ctx.Config.Video, _ctx.Log, ct))
                outcome.VideoPath = video;
            _ctx.RecordGeneration($"post{spec.PostNumber} reel", "video", "skia+ffmpeg", vsw.ElapsedMilliseconds);
        }
        foreach (var i in aiBgs) i?.Dispose();

        // 4) texts
        Files.WriteAtomic(Path.Combine(dir, "caption.txt"), CaptionWithHashtags(spec));
        Files.WriteAtomic(Path.Combine(dir, "alt_text.txt"), spec.AltText);
        Json.Save(ReportPath(_ctx, spec.PostNumber), outcome.Reports);
        _ctx.SaveState();
        return outcome;
    }

    public static string CaptionWithHashtags(PostSpec spec) =>
        spec.Caption.TrimEnd() + (spec.Hashtags.Count > 0 ? "\n\n" + string.Join(" ", spec.Hashtags) : "");

    public void Dispose()
    {
        _assets.Dispose();
        _brand.Dispose();
    }
}
