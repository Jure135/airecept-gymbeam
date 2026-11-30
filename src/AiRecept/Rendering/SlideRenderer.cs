using AiRecept.Models;
using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>Deterministic QA data collected while rendering (contrast, overflow, safe zones, assets).</summary>
public sealed class SlideReport
{
    public int Slide { get; set; }
    public string Template { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public List<TextCheck> Texts { get; set; } = new();
    public List<string> MissingAssets { get; set; } = new();
    public List<string> UsedAssets { get; set; } = new();
    public bool LogoDrawn { get; set; }
    public List<string> Notes { get; set; } = new();
}

public sealed class TextCheck
{
    public string Field { get; set; } = "";
    public string Text { get; set; } = "";
    public float FontSize { get; set; }
    public double Contrast { get; set; }
    public double Required { get; set; }
    public bool Overflow { get; set; }
    public bool Truncated { get; set; }
    public bool OutsideSafeZone { get; set; }
    public float[] Box { get; set; } = Array.Empty<float>();
}

/// <summary>
/// Renders slides from a <see cref="PostSpec"/>. The same template code produces static PNGs (t = ∞)
/// and animated reel frames (t = seconds since scene start), so a reel is just "slides in motion".
/// </summary>
public sealed class SlideRenderer
{
    public const int Width = 1080;
    public const int FeedHeight = 1350;   // 4:5 – the tallest feed format, most screen space
    public const int StoryHeight = 1920;  // 9:16 – stories & reels

    private readonly RenderBrand _brand;
    private readonly AssetLibrary _assets;

    public SlideRenderer(RenderBrand brand, AssetLibrary assets)
    {
        _brand = brand;
        _assets = assets;
    }

    public static bool IsVertical(PostFormat f) => f is PostFormat.StorySequence or PostFormat.Reel;
    public static int HeightFor(PostFormat f) => IsVertical(f) ? StoryHeight : FeedHeight;

    public SKImage RenderBackground(PostSpec post, SlideSpec slide, SKImage? aiPhoto) =>
        Backgrounds.Render(EffectiveBackground(slide, aiPhoto), Width, HeightFor(post.Format), _brand, post.PostNumber * 10 + slide.Index, aiPhoto);

    public static BackgroundStyle EffectiveBackground(SlideSpec slide, SKImage? aiPhoto) =>
        slide.Background == BackgroundStyle.AiPhoto && aiPhoto is null ? BackgroundStyle.BrandGradient : slide.Background;

    /// <summary>Renders a final static slide (PNG) and returns its QA report.</summary>
    public SlideReport RenderStatic(PostSpec post, SlideSpec slide, string outPath, SKImage? aiPhoto)
    {
        var h = HeightFor(post.Format);
        using var bg = RenderBackground(post, slide, aiPhoto);
        using var bgBitmap = SKBitmap.FromImage(bg);
        using var surface = SKSurface.Create(new SKImageInfo(Width, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        var report = new SlideReport { Slide = slide.Index, Template = slide.Template.ToString(), Width = Width, Height = h };
        surface.Canvas.DrawImage(bg, 0, 0, SKSamplingOptions.Default);
        DrawForeground(surface.Canvas, post, slide, EffectiveBackground(slide, aiPhoto), double.PositiveInfinity, report, bgBitmap);
        ImageOps.SavePng(surface, outPath);
        return report;
    }

    /// <summary>Draws all foreground elements of a slide at time t (∞ = final state).</summary>
    public void DrawForeground(SKCanvas canvas, PostSpec post, SlideSpec slide, BackgroundStyle bg, double t, SlideReport? report, SKBitmap? bgBitmap)
    {
        var scene = new Scene(canvas, _brand, _assets, post, slide, bg, t, report, bgBitmap);
        switch (slide.Template)
        {
            case SlideTemplate.Cover: scene.Cover(); break;
            case SlideTemplate.ProductHero: scene.ProductHero(); break;
            case SlideTemplate.Fact: scene.Fact(); break;
            case SlideTemplate.Stat: scene.Stat(); break;
            case SlideTemplate.Split: scene.Split(); break;
            case SlideTemplate.Grid: scene.Grid(); break;
            case SlideTemplate.Steps: scene.Steps(); break;
            case SlideTemplate.Cta: scene.Cta(); break;
        }
        scene.Chrome();
    }

    /// <summary>Template catalogue for the production prompt (kept next to the code that renders it).</summary>
    public static string TemplateCatalog() => """
| template | best for | fields used (others ignored) | copy limits |
|---|---|---|---|
| cover | first slide / hook, product teaser | kicker, headline (**highlight**), subheadline, badge (round sticker), asset_ids[0] (product, bottom-right) | headline ≤ 7 words, subheadline ≤ 14 words |
| product_hero | product showcase, single-image product post | kicker, headline, subheadline, asset_ids[0] (big, centred), badge, cta, footnote | headline ≤ 8 words |
| fact | one educational point per slide | kicker (use "01", "02"… as big number), headline, body OR bullets (≤ 4), asset_ids[0] (small, optional), footnote | headline ≤ 9 words, body ≤ 35 words, bullet ≤ 9 words |
| stat | one big verified number | kicker, stat_value (e.g. "22,5 g"), stat_label, body, asset_ids[0] (optional), footnote | stat_value ≤ 8 characters, body ≤ 30 words |
| split | compare two things (A vs B) | headline, items[0..1] (label, title, text, asset_id), badge (connector word e.g. "ILI"/"VS", optional), body, footnote | item text ≤ 14 words |
| grid | 2–4 options to vote on in comments (e.g. flavours) | headline, subheadline, items[0..3] (label = A/B/C/D, title, text, asset_id), body (instruction), footnote | title ≤ 3 words, text ≤ 6 words |
| steps | how-to / process / routine | headline, items[0..4] (label = 1..5, title, text), asset_ids[0] (optional), footnote | ≤ 5 steps, step text ≤ 14 words |
| cta | last slide: save / comment / share / link | headline, body, cta (pill), asset_ids[0] (optional), badge | headline ≤ 8 words |

Backgrounds: brand_solid (brand colour + big logo mark), brand_gradient (brand gradient with light beams), dark (near-black with brand glow), light (light grey with brand circle), festive (seasonal colour, bokeh, stars – for holiday content), ai_photo (photographic background from an image model – only if available).
Product style: cutout (white-background packshots are cut out automatically; others are shown on a white card), card (always on a white card), none.
Feed posts are 1080×1350 (4:5). Story/reel frames are 1080×1920 (9:16) and keep text inside the safe zone automatically.
""";

    // ==============================================================================================

    private sealed class Scene
    {
        private readonly SKCanvas _c;
        private readonly RenderBrand _b;
        private readonly AssetLibrary _a;
        private readonly PostSpec _p;
        private readonly SlideSpec _s;
        private readonly BackgroundStyle _bg;
        private readonly double _t;
        private readonly SlideReport _r;
        private readonly bool _measure;
        private readonly SKBitmap? _bgBitmap;
        private readonly int _w, _h;
        private readonly bool _story;
        private readonly float _m;
        private readonly SKRect _safe;

        // palette resolved for this background
        private readonly SKColor _text, _sub, _hl, _cardText, _accent, _pillBg, _pillFg;
        private readonly SKColor? _marker;
        private readonly bool _lightBg;

        public Scene(SKCanvas c, RenderBrand b, AssetLibrary a, PostSpec p, SlideSpec s, BackgroundStyle bg, double t, SlideReport? r, SKBitmap? bgBitmap)
        {
            _c = c; _b = b; _a = a; _p = p; _s = s; _bg = bg; _t = t; _r = r ?? new SlideReport(); _measure = r is not null; _bgBitmap = bgBitmap;
            _w = Width;
            _h = HeightFor(p.Format);
            _story = IsVertical(p.Format);
            _m = _story ? 84 : 76;
            // Instagram UI covers ~250 px at the top and ~360 px at the bottom of stories/reels.
            _safe = _story ? new SKRect(_m, 250, _w - _m - (p.Format == PostFormat.Reel ? 60 : 0), _h - 370) : new SKRect(_m, _m, _w - _m, _h - _m);
            _lightBg = Backgrounds.IsLight(bg);

            if (_lightBg)
            {
                _text = b.Dark; _sub = b.Dark.WithAlpha(210); _hl = b.Primary; _marker = null;
                _accent = b.Primary; _pillBg = b.Primary; _pillFg = SKColors.White;
            }
            else if (bg is BackgroundStyle.BrandSolid or BackgroundStyle.BrandGradient)
            {
                _text = SKColors.White; _sub = SKColors.White.WithAlpha(235); _hl = SKColors.White; _marker = b.Dark;
                _accent = b.Dark; _pillBg = b.Dark; _pillFg = SKColors.White;
            }
            else if (bg == BackgroundStyle.Festive)
            {
                _text = SKColors.White; _sub = SKColors.White.WithAlpha(235); _hl = SKColors.White; _marker = b.Primary;
                _accent = b.Primary; _pillBg = b.Primary; _pillFg = SKColors.White;
            }
            else
            {
                _text = SKColors.White; _sub = SKColors.White.WithAlpha(225); _hl = b.Primary; _marker = null;
                _accent = b.Primary; _pillBg = b.Primary; _pillFg = SKColors.White;
            }
            _cardText = b.Dark;
        }

        // ------------------------------------------------------------------ animation

        private sealed class Restore : IDisposable
        {
            private readonly SKCanvas? _c;
            public Restore(SKCanvas? c) => _c = c;
            public void Dispose() => _c?.Restore();
        }

        /// <summary>Staggered entrance (fade + rise, products also scale). No-op for static renders.</summary>
        private IDisposable Enter(int order, bool scale = false, SKPoint? pivot = null)
        {
            if (double.IsPositiveInfinity(_t)) return new Restore(null);
            var start = 0.12 + order * 0.12;
            var p = Math.Clamp((_t - start) / 0.5, 0, 1);
            var e = 1 - Math.Pow(1 - p, 3);
            _c.SaveLayer(new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * e)) });
            _c.Translate(0, (float)((1 - e) * 46));
            if (scale)
            {
                var pv = pivot ?? new SKPoint(_w / 2f, _h / 2f);
                var sc = (float)(0.9 + 0.1 * e + Math.Min(_t, 6) * 0.006); // slow push-in while the scene plays
                _c.Scale(sc, sc, pv.X, pv.Y);
            }
            return new Restore(_c);
        }

        // ------------------------------------------------------------------ text helper

        private TextLayoutResult Text(string field, string text, SKRect box, TextStyle style, SKColor? backdrop = null, float? drawWidth = null, bool vCenter = false)
        {
            var l = TextLayout.Fit(text, box, style, _b.Fonts);
            var top = vCenter ? box.MidY - l.Height / 2 : box.Top;
            var drawn = TextLayout.Draw(_c, l, box.Left, top, drawWidth ?? box.Width);
            if (!_measure) return l;
            // WCAG "large text" (≥ 18 pt, or ≥ 14 pt bold) at phone scale: a 1080 px post is shown ~390 pt wide (×0.36).
            var large = style.Large || l.FontSize >= 52 || (style.Weight >= 700 && l.FontSize >= 39);
            var required = large ? 3.0 : 4.5;
            double contrast;
            if (backdrop is { } bd) contrast = ImageOps.ContrastRatio(style.Color, bd);
            else contrast = _bgBitmap is null ? 21 : ImageOps.MinContrastInRect(_bgBitmap, drawn, style.Color);
            _r.Texts.Add(new TextCheck
            {
                Field = field,
                Text = TextLayout.StripMarkup(text),
                FontSize = l.FontSize,
                Contrast = Math.Round(contrast, 2),
                Required = required,
                Overflow = l.Overflow,
                Truncated = l.Truncated,
                OutsideSafeZone = drawn.Left < _safe.Left - 2 || drawn.Right > _safe.Right + 2 || drawn.Top < _safe.Top - 2 || drawn.Bottom > _safe.Bottom + 2,
                Box = new[] { drawn.Left, drawn.Top, drawn.Right, drawn.Bottom },
            });
            return l;
        }

        /// <summary>Copy that sits directly on the background: bolder/larger on brand colours so white type stays legible.</summary>
        private TextStyle OnBg(float max, float min, int weight = 600, SKTextAlign align = SKTextAlign.Left, int maxLines = 5)
        {
            var onBrand = _bg is BackgroundStyle.BrandSolid or BackgroundStyle.BrandGradient or BackgroundStyle.Festive;
            return Body(max, Math.Max(min, onBrand ? 40 : min), _sub, onBrand ? Math.Max(weight, 700) : weight, align, maxLines);
        }

        private SKColor FootnoteColor => _lightBg ? _b.Dark.WithAlpha(190)
            : _bg is BackgroundStyle.BrandSolid or BackgroundStyle.BrandGradient ? _b.Dark.WithAlpha(230)
            : SKColors.White.WithAlpha(215);

        /// <summary>White or brand-dark – whichever contrasts more with the actual background pixels in the area.</summary>
        private SKColor BestOn(SKRect area, SKColor fallback)
        {
            if (_bgBitmap is null) return fallback;
            var white = ImageOps.MinContrastInRect(_bgBitmap, area, SKColors.White);
            var dark = ImageOps.MinContrastInRect(_bgBitmap, area, _b.Dark);
            return white >= dark ? SKColors.White.WithAlpha(235) : _b.Dark.WithAlpha(235);
        }

        private TextStyle Headline(float max, float min, bool upper, SKTextAlign align = SKTextAlign.Left, int maxLines = 4, SKColor? color = null) => new()
        {
            Weight = 900, MaxSize = max, MinSize = min, Upper = upper, Align = align, LineHeight = upper ? (_marker is null ? 0.98f : 1.06f) : (_marker is null ? 1.04f : 1.12f),
            Tracking = upper ? -0.005f : -0.02f, Color = color ?? _text, Highlight = _hl, Marker = _marker, MaxLines = maxLines, Large = true,
        };

        private TextStyle Body(float max, float min, SKColor color, int weight = 500, SKTextAlign align = SKTextAlign.Left, int maxLines = 12) => new()
        {
            Weight = weight, MaxSize = max, MinSize = min, Color = color, Highlight = _b.Primary, LineHeight = 1.28f, Align = align, MaxLines = maxLines,
        };

        // ------------------------------------------------------------------ assets

        private (SKImage? Img, bool Cut) Asset(string? id)
        {
            if (string.IsNullOrWhiteSpace(id) || _s.ProductStyle == ProductStyle.None) return (null, false);
            if (!_a.Exists(id)) { if (!_r.MissingAssets.Contains(id)) _r.MissingAssets.Add(id); return (null, false); }
            var img = _a.Get(id, _s.ProductStyle == ProductStyle.Cutout, out var cut);
            if (img is not null && !_r.UsedAssets.Contains(id)) _r.UsedAssets.Add(id);
            return (img, cut);
        }

        private SKRect ProductIn(string? id, SKRect area, int order, float alignY = 1f, float rotation = 0)
        {
            var (img, cut) = Asset(id);
            if (img is null) return SKRect.Empty;
            using (Enter(order, scale: true, pivot: new SKPoint(area.MidX, area.Bottom)))
                return Draw.Product(_c, img, cut, area, alignY, rotation, _s.ProductStyle == ProductStyle.Card);
        }

        // ------------------------------------------------------------------ chrome (logo, counter)

        public void Chrome()
        {
            var logo = _lightBg ? _b.LogoDark : _b.LogoLight;
            var lh = _story ? 50f : 44f;
            using (_s.Index == 1 ? Enter(0) : new Restore(null)) // stays on screen through every cut of a reel
            {
                var rect = Draw.Logo(_c, logo, _safe.Left, _safe.Top, lh);
                _r.LogoDrawn = rect != SKRect.Empty;
            }

            if (_p.Format == PostFormat.Carousel && _p.Slides.Count > 1)
            {
                var label = $"{_s.Index}/{_p.Slides.Count}";
                using var font = new SKFont(_b.Fonts.Get(700), 26);
                var tw = font.MeasureText(label);
                var rect = new SKRect(_safe.Right - tw - 36, _safe.Top + 2, _safe.Right, _safe.Top + 44);
                using var bp = new SKPaint { IsAntialias = true, Color = (_lightBg ? _b.Dark : SKColors.Black).WithAlpha(_lightBg ? (byte)20 : (byte)55) };
                _c.DrawRoundRect(rect, 21, 21, bp);
                using var tp = new SKPaint { IsAntialias = true, Color = _lightBg ? _b.Dark : SKColors.White };
                _c.DrawText(label, rect.MidX, rect.MidY + 9, SKTextAlign.Center, font, tp);
            }

            if (!string.IsNullOrWhiteSpace(_s.Footnote) && _s.Template is not (SlideTemplate.ProductHero))
                Footnote(_s.Footnote, _safe.Bottom);
        }

        private void Footnote(string text, float bottom)
        {
            var box = new SKRect(_safe.Left, bottom - 64, _safe.Right - (_story ? 0 : 0), bottom);
            var color = BestOn(box, FootnoteColor);
            var achievable = _bgBitmap is null ? 21 : ImageOps.MinContrastInRect(_bgBitmap, box, color.WithAlpha(255), 0.01);
            using (Enter(9))
            {
                var style = new TextStyle { Weight = 600, MaxSize = 24, MinSize = 18, Color = color, LineHeight = 1.2f, MaxLines = 2 };
                if (achievable >= 4.5)
                {
                    Text("footnote", text, new SKRect(box.Left, box.Bottom - 56, box.Right, box.Bottom), style, vCenter: true);
                    return;
                }
                // small print on a busy/brand background: put it on a dark translucent pill so it stays readable
                var l = TextLayout.Fit(text, new SKRect(0, 0, box.Width - 36, 56), style, _b.Fonts);
                var pill = new SKRect(box.Left, box.Bottom - l.Height - 26, box.Left + l.MaxLineWidth + 36, box.Bottom);
                using (var pp = new SKPaint { IsAntialias = true, Color = _b.Dark.WithAlpha(215) })
                    _c.DrawRoundRect(pill, 18, 18, pp);
                Text("footnote", text, new SKRect(pill.Left + 18, pill.Top + 13, pill.Right - 18 + 2, pill.Bottom - 13),
                    new TextStyle { Weight = 600, MaxSize = l.FontSize, MinSize = 16, Color = SKColors.White, LineHeight = 1.2f, MaxLines = 2 }, _b.Dark);
            }
        }

        private float ContentTop => _safe.Top + (_story ? 120 : 100);

        // ------------------------------------------------------------------ templates

        public void Cover()
        {
            float y = ContentTop + (_story ? 40 : 10);
            if (!string.IsNullOrWhiteSpace(_s.Kicker))
                using (Enter(1)) y = Draw.Pill(_c, _s.Kicker, _safe.Left, y, _story ? 60 : 54, _pillBg, _pillFg, _b.Fonts).Bottom + 48; // room for carons (Š, Č, Ž)

            var hasProduct = _s.AssetIds.Count > 0;
            var headBox = new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 560 : (hasProduct ? 420 : 560)));
            TextLayoutResult head;
            using (Enter(2)) head = Text("headline", _s.Headline, headBox, Headline(_story ? 150 : 132, 60, upper: true, maxLines: 5));
            y += head.Height + 34;

            if (!string.IsNullOrWhiteSpace(_s.Subheadline))
            {
                var subBox = new SKRect(_safe.Left, y, _safe.Left + (_safe.Width * (hasProduct && !_story ? 0.47f : 0.92f)), y + 260);
                using (Enter(3)) y += Text("subheadline", _s.Subheadline, subBox, OnBg(_story ? 48 : 42, 28, 600, maxLines: 6)).Height + 24;
            }

            if (hasProduct)
            {
                var top = _story ? y + 10 : headBox.Top + head.Height + 6;
                var area = new SKRect(_w * (_story ? 0.16f : 0.47f), top, _w - _m * 0.35f, _safe.Bottom - (_story ? 30 : 60));
                var drawn = ProductIn(_s.AssetIds[0], area, 4, 1f, _story ? 0 : 4);
                if (!string.IsNullOrWhiteSpace(_s.Badge) && drawn != SKRect.Empty)
                    {
                    // sticker on the product's top-right shoulder – never over the copy on the left
                    var r = _story ? 130f : 112f;
                    var center = new SKPoint(Math.Min(drawn.Right - r * 0.15f, _w - r - 14), Math.Max(Math.Max(drawn.Top + r * 0.35f, _safe.Top + r), headBox.Top + head.Height + r + 16));
                    using (Enter(6)) Draw.Sticker(_c, center, r, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _s.Badge, _b.Fonts, 8);
                }
            }
            else if (!string.IsNullOrWhiteSpace(_s.Badge))
                using (Enter(6)) Draw.Sticker(_c, new SKPoint(_safe.Right - 120, _safe.Bottom - 190), 120, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _s.Badge, _b.Fonts);

            if (_p.Format == PostFormat.Carousel && _s.Index == 1)
            {
                using (Enter(7))
                {
                    var hy = _safe.Bottom - (string.IsNullOrWhiteSpace(_s.Footnote) ? 18 : 80);
                    using var font = new SKFont(_b.Fonts.Get(800), 28);
                    using var tp = new SKPaint { IsAntialias = true, Color = _text };
                    _c.DrawText("POVUCITE", _safe.Left, hy, SKTextAlign.Left, font, tp);
                    Draw.Arrow(_c, new SKPoint(_safe.Left + font.MeasureText("POVUCITE") + 18, hy - 10), 54, _text, 5);
                }
            }
            if (!string.IsNullOrWhiteSpace(_s.Cta))
                using (Enter(8)) Draw.Pill(_c, _s.Cta, _safe.Left, _safe.Bottom - 150, 64, _pillBg, _pillFg, _b.Fonts, maxWidth: _safe.Width * 0.6f);
        }

        public void ProductHero()
        {
            float y = ContentTop + (_story ? 30 : 0);
            if (!string.IsNullOrWhiteSpace(_s.Kicker))
                using (Enter(1)) y = Draw.Pill(_c, _s.Kicker, _w / 2f, y, _story ? 58 : 52, _pillBg, _pillFg, _b.Fonts, centered: true).Bottom + 28;

            TextLayoutResult head;
            var headBox = new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 380 : 260));
            using (Enter(2)) head = Text("headline", _s.Headline, headBox, Headline(_story ? 118 : 96, 54, upper: true, SKTextAlign.Center, 3));
            y += head.Height + 26;
            if (!string.IsNullOrWhiteSpace(_s.Subheadline))
            {
                var subBox = new SKRect(_safe.Left + 40, y, _safe.Right - 40, y + 150);
                using (Enter(3)) y += Text("subheadline", _s.Subheadline, subBox, OnBg(_story ? 46 : 40, 26, 600, SKTextAlign.Center, 3)).Height + 10;
            }

            var bottomReserve = (string.IsNullOrWhiteSpace(_s.Cta) ? 40 : 150) + (string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 50);
            var area = new SKRect(_safe.Left + 30, y + 10, _safe.Right - 30, _safe.Bottom - bottomReserve);
            using (var glow = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint(area.MidX, area.MidY + area.Height * 0.1f), area.Width * 0.55f, new[] { SKColors.White.WithAlpha(_lightBg ? (byte)0 : (byte)70), SKColors.White.WithAlpha(0) }, null, SKShaderTileMode.Clamp) })
                _c.DrawRect(area, glow);
            var drawn = ProductIn(_s.AssetIds.FirstOrDefault(), area, 4, 0.75f);
            if (!string.IsNullOrWhiteSpace(_s.Badge))
            {
                var anchor = drawn == SKRect.Empty ? new SKPoint(_safe.Right - 120, area.Top + 140) : new SKPoint(Math.Min(drawn.Right + 20, _safe.Right - 110), drawn.Top + 110);
                using (Enter(6)) Draw.Sticker(_c, anchor, _story ? 128 : 108, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _s.Badge, _b.Fonts, 10);
            }
            float cy = _safe.Bottom - (string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 50);
            if (!string.IsNullOrWhiteSpace(_s.Cta))
                using (Enter(7)) cy = Draw.Pill(_c, _s.Cta, _w / 2f, cy - 76, 72, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _b.Fonts, centered: true, maxWidth: _safe.Width).Top;
            if (!string.IsNullOrWhiteSpace(_s.Footnote))
            {
                var fb = new SKRect(_safe.Left, _safe.Bottom - 40, _safe.Right, _safe.Bottom);
                using (Enter(8)) Text("footnote", _s.Footnote, fb, new TextStyle { Weight = 600, MaxSize = 24, MinSize = 18, Color = BestOn(fb, FootnoteColor), Align = SKTextAlign.Center, MaxLines = 1 });
            }
        }

        public void Fact()
        {
            float y = ContentTop;
            var num = _s.Kicker.Trim();
            var isNumber = num.Length is > 0 and <= 3 && num.All(char.IsDigit);
            if (isNumber)
            {
                using (Enter(1))
                {
                    using var font = new SKFont(_b.Fonts.Get(900), _story ? 230 : 190);
                    var col = _lightBg ? _b.Primary : (_bg is BackgroundStyle.Dark ? _b.Primary : SKColors.White.WithAlpha(110));
                    using var p = new SKPaint { IsAntialias = true, Color = col };
                    var cap = font.Metrics.CapHeight;
                    _c.DrawText(num, _safe.Left - 6, y + cap, SKTextAlign.Left, font, p);
                    y += cap + 36;
                }
            }
            else if (num.Length > 0)
                using (Enter(1)) y = Draw.Pill(_c, num, _safe.Left, y, 52, _pillBg, _pillFg, _b.Fonts).Bottom + 28;

            TextLayoutResult head;
            using (Enter(2)) head = Text("headline", _s.Headline, new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 330 : 250)), Headline(_story ? 84 : 72, 42, upper: false, maxLines: 4));
            y += head.Height + 40;

            var hasProduct = _s.AssetIds.Count > 0;
            var footReserve = string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 74;
            var cardBottom = _safe.Bottom - footReserve - (hasProduct ? (_story ? 300 : 120) : 0);
            var card = new SKRect(_safe.Left, y, _safe.Right, Math.Max(y + 200, cardBottom));
            SKRect drawn;
            using (Enter(3)) drawn = CardWithBody(card, hasProduct && !_story ? 0.30f : 0f);

            if (hasProduct && _story)
            {
                // tall format: the image gets its own centred area under the card
                var inset = _safe.Width * 0.10f;
                ProductIn(_s.AssetIds[0], new SKRect(_safe.Left + inset, drawn.Bottom + 56, _safe.Right - inset, _safe.Bottom - footReserve - 20), 5, 0.2f, 3);
            }
            else if (hasProduct)
            {
                const float size = 330f;
                var area = new SKRect(_safe.Right - size + 30, card.Bottom - size * 0.72f, _safe.Right + 40, card.Bottom + size * 0.28f);
                ProductIn(_s.AssetIds[0], area, 5, 1f, 6);
            }
        }

        /// <summary>White card with body text and/or check-mark bullets.</summary>
        private SKRect CardWithBody(SKRect card, float reserveRight)
        {
            var bullets = _s.Bullets.Where(b => !string.IsNullOrWhiteSpace(b)).ToList();
            var pad = _story ? 52f : 46f;
            var innerW = card.Width - 2 * pad - card.Width * reserveRight;

            // measure first → shrink the card to its content
            float needed = pad;
            var bodyStyle = Body(_story ? 44 : 38, 26, _cardText, 500);
            TextLayoutResult? bodyLayout = null;
            if (!string.IsNullOrWhiteSpace(_s.Body))
            {
                bodyLayout = TextLayout.Fit(_s.Body, new SKRect(0, 0, innerW, card.Height - 2 * pad), bodyStyle, _b.Fonts);
                needed += bodyLayout.Height + (bullets.Count > 0 ? 34 : 0);
            }
            var bulletStyle = Body(_story ? 42 : 36, 24, _cardText, 600, maxLines: 3);
            var bulletLayouts = bullets.Select(b => TextLayout.Fit(b, new SKRect(0, 0, innerW - 74, 160), bulletStyle, _b.Fonts)).ToList();
            needed += bulletLayouts.Sum(l => Math.Max(l.Height, 48) + 30);
            needed += pad - (bulletLayouts.Count > 0 ? 30 : 0);
            var rect = new SKRect(card.Left, card.Top, card.Right, Math.Min(card.Bottom, card.Top + needed));

            Draw.Card(_c, rect, SKColors.White, 30, _lightBg ? 0.12f : 0.22f);
            float y = rect.Top + pad;
            if (bodyLayout is not null)
                y += Text("body", _s.Body, new SKRect(rect.Left + pad, y, rect.Left + pad + innerW, rect.Bottom - pad), bodyStyle, SKColors.White).Height + 34;
            for (int i = 0; i < bullets.Count; i++)
            {
                Draw.IconCheck(_c, new SKPoint(rect.Left + pad + 22, y + 22), 46, _b.Primary, SKColors.White);
                var l = Text($"bullet{i + 1}", bullets[i], new SKRect(rect.Left + pad + 74, y, rect.Left + pad + innerW, y + 160), bulletStyle, SKColors.White);
                y += Math.Max(l.Height, 48) + 30;
            }
            return rect;
        }

        public void Stat()
        {
            float y = ContentTop;
            if (!string.IsNullOrWhiteSpace(_s.Kicker))
                using (Enter(1)) y = Draw.Pill(_c, _s.Kicker, _safe.Left, y, 54, _pillBg, _pillFg, _b.Fonts).Bottom + 20;

            var hasProduct = _s.AssetIds.Count > 0;
            var statColor = _lightBg || _bg == BackgroundStyle.Dark ? _b.Primary : SKColors.White;
            TextLayoutResult stat;
            using (Enter(2))
                stat = Text("stat_value", _s.StatValue, new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 330 : 280)),
                    new TextStyle { Weight = 900, MaxSize = _story ? 300 : 270, MinSize = 110, Color = statColor, Tracking = -0.035f, LineHeight = 0.9f, MaxLines = 1, Large = true });
            y += stat.Height + 18;

            if (!string.IsNullOrWhiteSpace(_s.StatLabel))
                using (Enter(3)) y += Text("stat_label", _s.StatLabel, new SKRect(_safe.Left, y, _safe.Right, y + 170),
                    Headline(_story ? 64 : 54, 34, upper: false, maxLines: 3)).Height + 40;

            var footReserve = string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 74;
            var bottom = _safe.Bottom - footReserve;
            var hasBody = !string.IsNullOrWhiteSpace(_s.Body) || _s.Bullets.Count > 0;
            if (hasBody && hasProduct)
            {
                // card on the left, the product standing next to it on the right
                var cardRight = _story ? _safe.Right : _safe.Left + _safe.Width * 0.62f;
                var card = new SKRect(_safe.Left, y, cardRight, _story ? bottom - 420 : bottom);
                SKRect drawn;
                using (Enter(4)) drawn = CardWithBody(card, 0f);
                var area = _story
                    ? new SKRect(_safe.Left + _safe.Width * 0.2f, drawn.Bottom + 30, _safe.Right - _safe.Width * 0.2f, bottom)
                    : new SKRect(cardRight + 6, y - 40, _w - _m * 0.3f, Math.Min(bottom, Math.Max(drawn.Bottom + 80, y + 440)));
                ProductIn(_s.AssetIds[0], area, 5, 1f, _story ? 0 : 5);
            }
            else if (hasBody)
                using (Enter(4)) CardWithBody(new SKRect(_safe.Left, y, _safe.Right, bottom), 0f);
            else if (hasProduct)
                ProductIn(_s.AssetIds[0], new SKRect(_safe.Left + _safe.Width * 0.2f, y, _safe.Right, bottom), 5);
        }

        public void Split()
        {
            float y = ContentTop;
            TextLayoutResult head;
            using (Enter(1)) head = Text("headline", _s.Headline, new SKRect(_safe.Left, y, _safe.Right, y + 230), Headline(_story ? 92 : 78, 44, upper: false, SKTextAlign.Center, 3));
            y += head.Height + 44;

            var items = _s.Items.Take(2).ToList();
            var bodyH = string.IsNullOrWhiteSpace(_s.Body) ? 0f : (_story ? 170f : 130f);
            var footReserve = (string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 74) + bodyH;
            var gap = 34f;
            var cw = (_safe.Width - gap) / 2;
            var maxBottom = _safe.Bottom - footReserve;
            const float pad = 30f;
            var titleStyle = Body(_story ? 52 : 46, 28, _cardText, 800, maxLines: 3);
            var textStyle = Body(_story ? 40 : 34, 22, _cardText.WithAlpha(220), 500, maxLines: 8);
            var anyImage = items.Any(i => !string.IsNullOrWhiteSpace(i.AssetId) && _a.Exists(i.AssetId));
            var imgH = anyImage ? Math.Min(380f, (maxBottom - y) * 0.45f) : 0f;

            float Natural(SlideItem it)
            {
                var t = TextLayout.Fit(it.Title, new SKRect(0, 0, cw - 2 * pad, 150), titleStyle, _b.Fonts);
                var x = TextLayout.Fit(it.Text, new SKRect(0, 0, cw - 2 * pad, 420), textStyle, _b.Fonts);
                return pad + 56 + 24 + (anyImage ? imgH + 20 : 0) + t.Height + 16 + x.Height + pad + 10;
            }
            var cardH = Math.Min(maxBottom - y, Math.Max(_story ? 520f : 360f, items.Select(Natural).DefaultIfEmpty(360f).Max()));
            var top = y + Math.Max(0, (maxBottom - y - cardH) * (anyImage ? 0.15f : 0.35f));
            var bottom = top + cardH;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var rect = new SKRect(_safe.Left + i * (cw + gap), top, _safe.Left + i * (cw + gap) + cw, bottom);
                using (Enter(2 + i))
                {
                    Draw.Card(_c, rect, SKColors.White, 30, 0.22f);
                    var label = string.IsNullOrWhiteSpace(it.Label) ? ((char)('A' + i)).ToString() : it.Label;
                    Draw.Pill(_c, label, rect.Left + pad, rect.Top + pad, 56, _b.Primary, SKColors.White, _b.Fonts);
                    float iy = rect.Top + pad + 56 + 24;
                    var (img, _) = Asset(string.IsNullOrWhiteSpace(it.AssetId) ? null : it.AssetId);
                    if (img is not null)
                        Draw.ImageContain(_c, img, new SKRect(rect.Left + pad, iy, rect.Right - pad, iy + imgH), 0.5f);
                    if (anyImage) iy += imgH + 20;
                    var t = Text($"item{i + 1}_title", it.Title, new SKRect(rect.Left + pad, iy, rect.Right - pad, iy + 150), titleStyle, SKColors.White);
                    iy += t.Height + 16;
                    Text($"item{i + 1}_text", it.Text, new SKRect(rect.Left + pad, iy, rect.Right - pad, rect.Bottom - pad), textStyle, SKColors.White);
                }
            }
            if (!string.IsNullOrWhiteSpace(_s.Badge) && items.Count == 2)
            {
                using (Enter(5))
                {
                    var center = new SKPoint(_w / 2f, top + cardH * 0.5f);
                    using var bp = new SKPaint { IsAntialias = true, Color = _b.Dark };
                    _c.DrawCircle(center, 58, bp);
                    using var ring = new SKPaint { IsAntialias = true, Color = SKColors.White, Style = SKPaintStyle.Stroke, StrokeWidth = 6 };
                    _c.DrawCircle(center, 58, ring);
                    var l = TextLayout.Fit(_s.Badge, new SKRect(0, 0, 90, 60), new TextStyle { Weight = 900, MaxSize = 38, MinSize = 18, Color = SKColors.White, Upper = true, Align = SKTextAlign.Center, MaxLines = 1 }, _b.Fonts);
                    TextLayout.Draw(_c, l, center.X - 45, center.Y - l.Height / 2, 90);
                }
            }
            if (!string.IsNullOrWhiteSpace(_s.Body))
            {
                var bb = new SKRect(_safe.Left, bottom + 34, _safe.Right, bottom + 34 + bodyH - 20);
                using (Enter(6)) Text("body", _s.Body, bb, OnBg(_story ? 46 : 40, 26, 700, SKTextAlign.Center, 3));
            }
        }

        public void Grid()
        {
            float y = ContentTop;
            TextLayoutResult head;
            using (Enter(1)) head = Text("headline", _s.Headline, new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 300 : 210)), Headline(_story ? 96 : 76, 44, upper: true, SKTextAlign.Center, 3));
            y += head.Height + 22;
            if (!string.IsNullOrWhiteSpace(_s.Subheadline))
                using (Enter(2)) y += Text("subheadline", _s.Subheadline, new SKRect(_safe.Left + 20, y, _safe.Right - 20, y + 120), OnBg(_story ? 44 : 40, 24, 600, SKTextAlign.Center, 2)).Height + 30;
            else y += 16;

            var items = _s.Items.Take(4).ToList();
            var footReserve = (string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 70) + (string.IsNullOrWhiteSpace(_s.Body) ? 0 : (_story ? 150 : 104));
            var bottom = _safe.Bottom - footReserve;
            int cols = items.Count == 3 ? 3 : 2;
            int rows = (int)Math.Ceiling(items.Count / (double)cols);
            var gap = 26f;
            var cw = (_safe.Width - gap * (cols - 1)) / cols;
            var ch = (bottom - y - gap * (rows - 1)) / rows;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                int col = i % cols, row = i / cols;
                var rect = SKRect.Create(_safe.Left + col * (cw + gap), y + row * (ch + gap), cw, ch);
                using (Enter(3 + i, scale: true, pivot: new SKPoint(rect.MidX, rect.MidY)))
                {
                    Draw.Card(_c, rect, SKColors.White, 28, 0.22f);
                    var titleH = Math.Min(130f, ch * 0.30f);
                    var (img, cut) = Asset(string.IsNullOrWhiteSpace(it.AssetId) ? null : it.AssetId);
                    if (img is not null)
                        Draw.ImageContain(_c, img, new SKRect(rect.Left + 18, rect.Top + 18, rect.Right - 18, rect.Bottom - titleH - 6), 0.5f);
                    var label = string.IsNullOrWhiteSpace(it.Label) ? ((char)('A' + i)).ToString() : it.Label;
                    using (var lp = new SKPaint { IsAntialias = true, Color = _b.Primary })
                        _c.DrawCircle(rect.Left + 50, rect.Top + 50, 38, lp);
                    using (var font = new SKFont(_b.Fonts.Get(900), 44))
                    using (var tp = new SKPaint { IsAntialias = true, Color = SKColors.White })
                        _c.DrawText(label, rect.Left + 50, rect.Top + 50 + font.Metrics.CapHeight / 2, SKTextAlign.Center, font, tp);
                    var tb = new SKRect(rect.Left + 16, rect.Bottom - titleH, rect.Right - 16, rect.Bottom - 12);
                    var title = string.IsNullOrWhiteSpace(it.Text) ? it.Title : $"{it.Title}\n{it.Text}";
                    Text($"item{i + 1}", title, tb, Body(cols == 3 ? 30 : 36, 18, _cardText, 800, SKTextAlign.Center, 3), SKColors.White, vCenter: true);
                }
            }

            if (!string.IsNullOrWhiteSpace(_s.Body))
            {
                using (Enter(8))
                {
                    var bb = new SKRect(_safe.Left + 80, bottom + 26, _safe.Right, bottom + (_story ? 140 : 96));
                    Draw.IconComment(_c, SKRect.Create(_safe.Left + 4, bb.Top + 6, 54, 50), _text, 5);
                    Text("body", _s.Body, bb, Body(_story ? 46 : 42, 39, _text, 800, maxLines: 2), vCenter: true);
                }
            }
        }

        public void Steps()
        {
            float y = ContentTop;
            TextLayoutResult head;
            using (Enter(1)) head = Text("headline", _s.Headline, new SKRect(_safe.Left, y, _safe.Right, y + 230), Headline(_story ? 88 : 74, 42, upper: false, maxLines: 3));
            y += head.Height + 40;

            var items = _s.Items.Take(5).ToList();
            var footReserve = string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 74;
            var hasProduct = _s.AssetIds.Count > 0;
            var maxBottom = _safe.Bottom - footReserve;
            const float pad = 44f, rowGap = 34f;
            var innerW = _safe.Width - 2 * pad - 96 - (hasProduct && !_story ? _safe.Width * 0.24f : 0);
            var titleStyle = Body(_story ? 46 : 40, 26, _cardText, 800, maxLines: 2);
            var textStyle = Body(_story ? 40 : 34, 22, _cardText.WithAlpha(215), 500, maxLines: 3);

            var rows = items.Select(it =>
            {
                var t = TextLayout.Fit(it.Title, new SKRect(0, 0, innerW, 140), titleStyle, _b.Fonts);
                var x = string.IsNullOrWhiteSpace(it.Text) ? null : TextLayout.Fit(it.Text, new SKRect(0, 0, innerW, 160), textStyle, _b.Fonts);
                return Math.Max(72f, t.Height + (x is null ? 0 : 12 + x.Height));
            }).ToList();
            var natural = 2 * pad + rows.Sum() + rowGap * Math.Max(0, rows.Count - 1);
            var card = new SKRect(_safe.Left, y, _safe.Right, y + Math.Min(maxBottom - y, natural));
            using (Enter(2)) Draw.Card(_c, card, SKColors.White, 30, 0.22f);
            float iy = card.Top + pad;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                using (Enter(3 + i))
                {
                    var cx = card.Left + pad + 36;
                    using (var cp = new SKPaint { IsAntialias = true, Color = _b.Primary })
                        _c.DrawCircle(cx, iy + 34, 36, cp);
                    using (var font = new SKFont(_b.Fonts.Get(900), 38))
                    using (var tp = new SKPaint { IsAntialias = true, Color = SKColors.White })
                        _c.DrawText(string.IsNullOrWhiteSpace(it.Label) ? (i + 1).ToString() : it.Label, cx, iy + 34 + font.Metrics.CapHeight / 2, SKTextAlign.Center, font, tp);
                    var tx = card.Left + pad + 96;
                    var tl = Text($"step{i + 1}_title", it.Title, new SKRect(tx, iy + 4, tx + innerW, iy + 144), titleStyle, SKColors.White);
                    if (!string.IsNullOrWhiteSpace(it.Text))
                        Text($"step{i + 1}_text", it.Text, new SKRect(tx, iy + 4 + tl.Height + 12, tx + innerW, iy + 4 + tl.Height + 172), textStyle, SKColors.White);
                    if (i < items.Count - 1)
                    {
                        using var lp = new SKPaint { IsAntialias = true, Color = _b.Dark.WithAlpha(26), StrokeWidth = 2 };
                        var ly = iy + rows[i] + rowGap / 2;
                        _c.DrawLine(tx, ly, card.Right - pad, ly, lp);
                    }
                }
                iy += rows[i] + rowGap;
            }
            if (hasProduct)
            {
                var size = _story ? 520f : _safe.Width * 0.36f;
                var area = _story
                    ? new SKRect(_safe.Left + _safe.Width * 0.18f, card.Bottom + 24, _safe.Right - _safe.Width * 0.18f, maxBottom)
                    : new SKRect(card.Right - size + 30, card.Bottom - size * 0.80f, card.Right + 40, Math.Min(maxBottom + 40, card.Bottom + size * 0.35f));
                ProductIn(_s.AssetIds[0], area, 9, 1f, _story ? 0 : 6);
            }
        }

        public void Cta()
        {
            float y = ContentTop + (_story ? 60 : 30);
            TextLayoutResult head;
            using (Enter(1)) head = Text("headline", _s.Headline, new SKRect(_safe.Left, y, _safe.Right, y + (_story ? 420 : 300)), Headline(_story ? 120 : 100, 50, upper: true, SKTextAlign.Center, 4));
            y += head.Height + 34;
            if (!string.IsNullOrWhiteSpace(_s.Body))
                using (Enter(2)) y += Text("body", _s.Body, new SKRect(_safe.Left + 30, y, _safe.Right - 30, y + 240), OnBg(_story ? 48 : 40, 26, 600, SKTextAlign.Center, 5)).Height + 40;

            // save / share / comment icons – feed only (in reels/stories the action is the link, the product gets the space)
            if (!_story) using (Enter(3))
            {
                var size = _story ? 120f : 104f;
                var gap = 44f;
                var total = size * 3 + gap * 2;
                var x0 = _w / 2f - total / 2;
                var circleBg = _lightBg ? _b.Primary : SKColors.White;
                var iconCol = _lightBg ? SKColors.White : _b.Primary;
                for (int i = 0; i < 3; i++)
                {
                    var cx = x0 + i * (size + gap) + size / 2;
                    using (var bp = new SKPaint { IsAntialias = true, Color = circleBg })
                        _c.DrawCircle(cx, y + size / 2, size / 2, bp);
                    var ir = SKRect.Create(cx - size * 0.2f, y + size * 0.27f, size * 0.4f, size * 0.46f);
                    if (i == 0) Draw.IconBookmark(_c, ir, iconCol, size * 0.07f);
                    else if (i == 1) Draw.IconComment(_c, SKRect.Create(cx - size * 0.22f, y + size * 0.27f, size * 0.44f, size * 0.42f), iconCol, size * 0.07f);
                    else Draw.IconSend(_c, SKRect.Create(cx - size * 0.22f, y + size * 0.28f, size * 0.44f, size * 0.42f), iconCol, size * 0.07f);
                }
                y += size + 40;
            }

            var bottomReserve = (string.IsNullOrWhiteSpace(_s.Cta) ? 20 : 120) + (string.IsNullOrWhiteSpace(_s.Footnote) ? 0 : 60);
            if (_s.AssetIds.Count > 0)
            {
                var area = new SKRect(_safe.Left + 80, y, _safe.Right - 80, _safe.Bottom - bottomReserve);
                var drawn = ProductIn(_s.AssetIds[0], area, 4, 1f);
                if (!string.IsNullOrWhiteSpace(_s.Badge) && drawn != SKRect.Empty)
                    using (Enter(6)) Draw.Sticker(_c, new SKPoint(Math.Min(drawn.Right, _safe.Right - 110), drawn.Top + 100), 100, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _s.Badge, _b.Fonts, 10);
            }
            if (!string.IsNullOrWhiteSpace(_s.Cta))
                using (Enter(7)) Draw.Pill(_c, _s.Cta, _w / 2f, _safe.Bottom - bottomReserve + 30, 76, _lightBg ? _b.Primary : SKColors.White, _lightBg ? SKColors.White : _b.Primary, _b.Fonts, centered: true, maxWidth: _safe.Width);
        }
    }
}
