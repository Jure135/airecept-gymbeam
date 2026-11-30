using AiRecept.Core;
using AiRecept.Models;
using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>Runtime brand kit for rendering: colours, fonts, logo variants and the watermark mark.</summary>
public sealed class RenderBrand : IDisposable
{
    public SKColor Primary { get; init; }
    public SKColor Secondary { get; init; }
    public SKColor Dark { get; init; }
    public SKColor Light { get; init; }
    public SKColor OnPrimary { get; init; }
    /// <summary>Seasonal colour (e.g. packaging green) – from the brand analysis palette, role "seasonal".</summary>
    public SKColor Seasonal { get; init; }
    public SKColor SeasonalAccent { get; init; }
    public required FontSet Fonts { get; init; }
    public SKImage? LogoLight { get; init; }
    public SKImage? LogoDark { get; init; }
    public SKImage? Mark { get; init; }
    public string Handle { get; init; } = "";
    public string BrandName { get; init; } = "";

    public static RenderBrand Create(RunContext ctx, ResearchResult research, BrandAnalysis? analysis)
    {
        var k = research.BrandKit;
        var primary = ImageOps.ParseColor(k.Primary, new SKColor(0xFF, 0x41, 0x00));
        var dark = ImageOps.ParseColor(k.Dark, new SKColor(0x1A, 0x1A, 0x1A));

        // Seasonal colours only if the analysis found them (e.g. in official packaging); otherwise brand dark.
        var seasonal = analysis?.Palette.Where(p => p.Role.Equals("seasonal", StringComparison.OrdinalIgnoreCase)).ToList() ?? new();
        var seasonalMain = seasonal.Count > 0 ? ImageOps.ParseColor(seasonal[0].Hex, dark) : dark;
        var seasonalAccent = seasonal.Count > 1 ? ImageOps.ParseColor(seasonal[1].Hex, primary) : primary;

        SKImage? Img(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel)) return null;
            var p = ctx.Abs(rel);
            if (!File.Exists(p)) return null;
            using var bmp = ImageOps.Load(p);
            return SKImage.FromBitmap(bmp);
        }

        return new RenderBrand
        {
            Primary = primary,
            Secondary = ImageOps.ParseColor(k.Secondary, new SKColor(0xFF, 0x8C, 0x32)),
            Dark = dark,
            Light = ImageOps.ParseColor(k.Light, new SKColor(0xF2, 0xF2, 0xF2)),
            OnPrimary = ImageOps.ParseColor(k.OnPrimary, SKColors.White),
            Seasonal = seasonalMain,
            SeasonalAccent = seasonalAccent,
            Fonts = new FontSet(k.FontFiles.ToDictionary(kv => kv.Key, kv => ctx.Abs(kv.Value)), k.FontFamily),
            LogoLight = Img(k.LogoLightPng),
            LogoDark = Img(k.LogoDarkPng),
            Mark = Img(k.MarkPng),
            Handle = research.Instagram.Handle,
            BrandName = k.BrandName,
        };
    }

    public void Dispose()
    {
        Fonts.Dispose();
        LogoLight?.Dispose();
        LogoDark?.Dispose();
        Mark?.Dispose();
    }
}

/// <summary>Loads official product images on demand and caches background-free cut-outs.</summary>
public sealed class AssetLibrary : IDisposable
{
    private readonly RunContext _ctx;
    private readonly Dictionary<string, Asset> _assets;
    private readonly Dictionary<string, SKImage> _cache = new();
    private readonly string _cutoutDir;

    public AssetLibrary(RunContext ctx, ResearchResult research)
    {
        _ctx = ctx;
        _assets = research.Assets.ToDictionary(a => a.Id, a => a, StringComparer.OrdinalIgnoreCase);
        _cutoutDir = Path.Combine(ctx.CreateDir, "_cutouts");
        Directory.CreateDirectory(_cutoutDir);
    }

    public bool Exists(string id) => _assets.ContainsKey(id);
    public Asset? Info(string id) => _assets.GetValueOrDefault(id);

    /// <summary>Returns the image; when a cut-out is requested and the asset is a white-background packshot, the cut-out.</summary>
    public SKImage? Get(string id, bool cutout, out bool isCutout)
    {
        isCutout = false;
        if (!_assets.TryGetValue(id, out var asset)) return null;
        var useCutout = cutout && asset.WhiteBackground;
        var key = (useCutout ? "cut:" : "raw:") + asset.Id;
        if (_cache.TryGetValue(key, out var cached)) { isCutout = useCutout; return cached; }

        var src = _ctx.Abs(asset.LocalPath);
        if (!File.Exists(src)) return null;
        SKImage img;
        if (useCutout)
        {
            var cutPath = Path.Combine(_cutoutDir, $"{asset.Id}.v{ImageOps.CutoutVersion}.png");
            if (!File.Exists(cutPath))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                using var bmp = ImageOps.Load(src);
                using var scaled = Downscale(bmp, 1600);
                using var cut = ImageOps.CutOutWhiteBackground(scaled);
                ImageOps.SavePng(cut, cutPath);
                _ctx.RecordGeneration($"cutout {asset.Id}", "cutout", "local", sw.ElapsedMilliseconds);
            }
            using var c = ImageOps.Load(cutPath);
            img = SKImage.FromBitmap(c);
            isCutout = true;
        }
        else
        {
            using var bmp = ImageOps.Load(src);
            using var scaled = Downscale(bmp, 1600);
            img = SKImage.FromBitmap(scaled);
        }
        _cache[key] = img;
        return img;
    }

    private static SKBitmap Downscale(SKBitmap bmp, int maxEdge)
    {
        var s = Math.Min(1.0, (double)maxEdge / Math.Max(bmp.Width, bmp.Height));
        return s >= 1.0 ? bmp.Copy() : ImageOps.Resize(bmp, (int)(bmp.Width * s), (int)(bmp.Height * s));
    }

    public void Dispose()
    {
        foreach (var i in _cache.Values) i.Dispose();
    }
}
