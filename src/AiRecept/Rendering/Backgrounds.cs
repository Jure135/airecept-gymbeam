using AiRecept.Models;
using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>
/// Procedural, brand-safe backgrounds built only from the verified brand kit (colours, logo mark):
/// solid brand colour with a giant mark watermark (like the brand's own promo graphics), gradient with
/// light "beams", dark, light and festive variants. Optional AI photo with a legibility scrim.
/// </summary>
public static class Backgrounds
{
    private static SKImage? _noise;

    public static SKImage Render(BackgroundStyle style, int w, int h, RenderBrand b, int seed, SKImage? aiPhoto)
    {
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        var c = surface.Canvas;
        switch (style)
        {
            case BackgroundStyle.AiPhoto when aiPhoto is not null:
                Draw.ImageCover(c, aiPhoto, new SKRect(0, 0, w, h));
                Scrim(c, w, h, b.Dark);
                break;
            case BackgroundStyle.Dark:
                DarkBg(c, w, h, b);
                break;
            case BackgroundStyle.Light:
                LightBg(c, w, h, b);
                break;
            case BackgroundStyle.Festive:
                FestiveBg(c, w, h, b, seed);
                break;
            case BackgroundStyle.BrandSolid:
                SolidBg(c, w, h, b, seed);
                break;
            default:
                GradientBg(c, w, h, b, seed);
                break;
        }
        Grain(c, w, h, style is BackgroundStyle.Light ? (byte)7 : (byte)11);
        return surface.Snapshot();
    }

    /// <summary>True when foreground text should be dark on this background.</summary>
    public static bool IsLight(BackgroundStyle style) => style == BackgroundStyle.Light;

    // Text sits mostly in the upper-left; highlights and the watermark stay subtle there so white type keeps ≥ 3:1.
    private static void SolidBg(SKCanvas c, int w, int h, RenderBrand b, int seed)
    {
        c.Clear(b.Primary);
        Radial(c, new SKPoint(w * 0.95f, h * 0.30f), w * 0.8f, SKColors.White.WithAlpha(20));
        Watermark(c, w, h, b, SKColors.White, 24, seed);
        Vertical(c, w, h, SKColors.Transparent, Darken(b.Primary, 0.35f).WithAlpha(90), 0.5f);
    }

    private static void GradientBg(SKCanvas c, int w, int h, RenderBrand b, int seed)
    {
        using (var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w * 0.6f, h),
                new[] { b.Primary, Darken(b.Primary, 0.10f), Darken(b.Primary, 0.24f) }, new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp),
        })
            c.DrawRect(0, 0, w, h, p);
        Radial(c, new SKPoint(w * 1.0f, h * 0.0f), w * 0.7f, b.Secondary.WithAlpha(70));

        // light "beams" – diagonal translucent bands
        c.Save();
        c.RotateDegrees(-28, w / 2f, h / 2f);
        var rnd = new Random(seed);
        for (int i = 0; i < 3; i++)
        {
            var x = w * (0.05f + 0.33f * i) + rnd.Next(-40, 40);
            var bw = w * (0.10f + 0.06f * (float)rnd.NextDouble());
            using var bp = new SKPaint
            {
                Shader = SKShader.CreateLinearGradient(new SKPoint(x, 0), new SKPoint(x + bw, 0),
                    new[] { SKColors.White.WithAlpha(0), SKColors.White.WithAlpha(16), SKColors.White.WithAlpha(0) }, null, SKShaderTileMode.Clamp),
            };
            c.DrawRect(x, -h, bw, h * 3, bp);
        }
        c.Restore();
        Watermark(c, w, h, b, SKColors.White, 20, seed);
    }

    private static void DarkBg(SKCanvas c, int w, int h, RenderBrand b)
    {
        c.Clear(b.Dark);
        Radial(c, new SKPoint(w * 0.92f, h * 0.98f), w * 0.85f, b.Primary.WithAlpha(150));
        Radial(c, new SKPoint(w * 0.02f, h * 0.0f), w * 0.6f, b.Secondary.WithAlpha(60));
        Watermark(c, w, h, b, SKColors.White, 12, 7);
    }

    private static void LightBg(SKCanvas c, int w, int h, RenderBrand b)
    {
        c.Clear(Blend(b.Light, SKColors.White, 0.4f));
        using (var p = new SKPaint { IsAntialias = true, Color = b.Primary })
            c.DrawCircle(w * 1.02f, h * 1.04f, w * 0.62f, p);
        using (var p = new SKPaint { IsAntialias = true, Color = b.Secondary.WithAlpha(60) })
            c.DrawCircle(w * 1.02f, h * 1.04f, w * 0.78f, p);
        Watermark(c, w, h, b, b.Primary, 16, 3);
    }

    private static void FestiveBg(SKCanvas c, int w, int h, RenderBrand b, int seed)
    {
        var baseColor = b.Seasonal;
        c.Clear(baseColor);
        Radial(c, new SKPoint(w * 0.5f, h * 0.38f), w * 0.95f, Blend(baseColor, SKColors.White, 0.18f).WithAlpha(150));
        Vertical(c, w, h, SKColors.Transparent, Darken(baseColor, 0.35f).WithAlpha(160), 0.5f);

        var rnd = new Random(seed * 31 + 7);
        var palette = new[] { b.Primary, b.SeasonalAccent, SKColors.White };
        // soft bokeh lights
        for (int i = 0; i < 26; i++)
        {
            var col = palette[rnd.Next(palette.Length)];
            var r = (float)(w * (0.008 + rnd.NextDouble() * 0.03));
            using var p = new SKPaint
            {
                IsAntialias = true,
                Color = col.WithAlpha((byte)rnd.Next(40, 120)),
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, r * 0.6f),
            };
            c.DrawCircle((float)(rnd.NextDouble() * w), (float)(rnd.NextDouble() * h), r, p);
        }
        // sharp stars and snow stay out of the copy area – next to letters they read as dots and diacritics
        var copy = new SKRect(w * 0.05f, h * 0.12f, w * 0.93f, h * 0.58f);
        for (int i = 0; i < 12; i++)
        {
            var col = i % 3 == 0 ? b.Primary : (i % 3 == 1 ? b.SeasonalAccent : SKColors.White);
            var at = new SKPoint((float)(rnd.NextDouble() * w), (float)(rnd.NextDouble() * h));
            var r = (float)(w * (0.008 + rnd.NextDouble() * 0.018));
            var alpha = (byte)rnd.Next(120, 230);
            var turn = rnd.Next(0, 45);
            if (!copy.Contains(at)) Draw.Star(c, at, r, col.WithAlpha(alpha), turn);
        }
        using (var sp = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(110) })
            for (int i = 0; i < 140; i++)
            {
                var at = new SKPoint((float)(rnd.NextDouble() * w), (float)(rnd.NextDouble() * h));
                var r = (float)(1.5 + rnd.NextDouble() * 3.2);
                if (!copy.Contains(at)) c.DrawCircle(at, r, sp);
            }
        Watermark(c, w, h, b, SKColors.White, 10, seed);
    }

    private static void Scrim(SKCanvas c, int w, int h, SKColor dark)
    {
        using var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, h),
                new[] { dark.WithAlpha(150), dark.WithAlpha(20), dark.WithAlpha(40), dark.WithAlpha(190) },
                new[] { 0f, 0.35f, 0.6f, 1f }, SKShaderTileMode.Clamp),
        };
        c.DrawRect(0, 0, w, h, p);
    }

    /// <summary>The brand mark, huge and subtle, cropped by the canvas edge (as in the brand's own promo images).</summary>
    private static void Watermark(SKCanvas c, int w, int h, RenderBrand b, SKColor tint, byte alpha, int seed)
    {
        if (b.Mark is null) return;
        var target = w * 1.25f;
        var s = target / b.Mark.Width;
        var mw = b.Mark.Width * s;
        var mh = b.Mark.Height * s;
        var cx = w * (seed % 2 == 0 ? 0.62f : 0.40f);
        var cy = h * 0.60f;
        using var p = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateBlendMode(tint.WithAlpha(alpha), SKBlendMode.SrcIn),
        };
        c.Save();
        c.RotateDegrees(-8, cx, cy);
        c.DrawImage(b.Mark, SKRect.Create(cx - mw / 2, cy - mh / 2, mw, mh), ImageOps.HighQuality, p);
        c.Restore();
    }

    private static void Radial(SKCanvas c, SKPoint center, float radius, SKColor color)
    {
        using var p = new SKPaint
        {
            Shader = SKShader.CreateRadialGradient(center, radius, new[] { color, color.WithAlpha(0) }, null, SKShaderTileMode.Clamp),
        };
        c.DrawPaint(p);
    }

    private static void Vertical(SKCanvas c, int w, int h, SKColor top, SKColor bottom, float start)
    {
        using var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, h * start), new SKPoint(0, h), new[] { top, bottom }, null, SKShaderTileMode.Clamp),
        };
        c.DrawRect(0, 0, w, h, p);
    }

    private static void Grain(SKCanvas c, int w, int h, byte strength)
    {
        _noise ??= CreateNoise();
        using var p = new SKPaint
        {
            Shader = _noise.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat),
            Color = SKColors.White.WithAlpha(strength),
            BlendMode = SKBlendMode.Overlay,
        };
        c.DrawRect(0, 0, w, h, p);
    }

    private static SKImage CreateNoise()
    {
        var rnd = new Random(1234);
        using var bmp = new SKBitmap(new SKImageInfo(256, 256, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (int y = 0; y < 256; y++)
        for (int x = 0; x < 256; x++)
        {
            var v = (byte)rnd.Next(0, 256);
            bmp.SetPixel(x, y, new SKColor(v, v, v, 255));
        }
        return SKImage.FromBitmap(bmp);
    }

    public static SKColor Darken(SKColor c, float amount) =>
        new((byte)(c.Red * (1 - amount)), (byte)(c.Green * (1 - amount)), (byte)(c.Blue * (1 - amount)), c.Alpha);

    public static SKColor Blend(SKColor a, SKColor b, float t) =>
        new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), 255);
}
