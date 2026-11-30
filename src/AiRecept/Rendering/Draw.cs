using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>Reusable drawing primitives: cards, pills, stickers, icons, product placement, logo.</summary>
public static class Draw
{
    public static void Card(SKCanvas c, SKRect r, SKColor color, float radius = 28, float shadow = 0.18f)
    {
        if (shadow > 0)
        {
            using var sp = new SKPaint
            {
                IsAntialias = true,
                Color = new SKColor(0, 0, 0, (byte)(255 * shadow)),
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 22),
            };
            var sr = r;
            sr.Offset(0, 14);
            c.DrawRoundRect(sr, radius, radius, sp);
        }
        using var p = new SKPaint { IsAntialias = true, Color = color };
        c.DrawRoundRect(r, radius, radius, p);
    }

    /// <summary>Rounded "pill" label; returns its rectangle. (x,y) = top-left, or top-center when centered.</summary>
    public static SKRect Pill(SKCanvas c, string text, float x, float y, float height, SKColor bg, SKColor fg, FontSet fonts,
        int weight = 800, bool centered = false, float? maxWidth = null, bool upper = true)
    {
        var t = upper ? TextLayout.UpperSmart(text) : text;
        var size = height * 0.42f;
        using var font = new SKFont(fonts.Get(weight), size);
        var tracking = size * 0.06f;
        var tw = TextLayout.Measure(font, t, tracking);
        var padX = height * 0.55f;
        if (maxWidth is { } mw && tw + 2 * padX > mw)
        {
            size *= (mw - 2 * padX) / tw;
            font.Size = size;
            tracking = size * 0.06f;
            tw = TextLayout.Measure(font, t, tracking);
        }
        var w = tw + 2 * padX;
        var left = centered ? x - w / 2 : x;
        var rect = new SKRect(left, y, left + w, y + height);
        using var bp = new SKPaint { IsAntialias = true, Color = bg };
        c.DrawRoundRect(rect, height / 2, height / 2, bp);
        using var tp = new SKPaint { IsAntialias = true, Color = fg };
        var baseline = y + height / 2 + (font.Metrics.CapHeight > 0 ? font.Metrics.CapHeight : size * 0.72f) / 2;
        var cx = left + padX;
        foreach (var ch in t)
        {
            var s = ch.ToString();
            c.DrawText(s, cx, baseline, SKTextAlign.Left, font, tp);
            cx += font.MeasureText(s) + tracking;
        }
        return rect;
    }

    /// <summary>Round sticker with 1–3 short lines of text, slightly rotated (energetic, social-native look).</summary>
    public static void Sticker(SKCanvas c, SKPoint center, float radius, SKColor bg, SKColor fg, string text, FontSet fonts, float rotation = -10)
    {
        c.Save();
        c.RotateDegrees(rotation, center.X, center.Y);
        using (var sp = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 60), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 16) })
            c.DrawCircle(center.X, center.Y + 10, radius, sp);
        using (var bp = new SKPaint { IsAntialias = true, Color = bg })
            c.DrawCircle(center, radius, bp);
        using (var ring = new SKPaint { IsAntialias = true, Color = fg.WithAlpha(90), Style = SKPaintStyle.Stroke, StrokeWidth = radius * 0.035f })
            c.DrawCircle(center, radius * 0.86f, ring);

        var box = SKRect.Create(center.X - radius * 0.72f, center.Y - radius * 0.62f, radius * 1.44f, radius * 1.24f);
        var style = new TextStyle { Weight = 900, MaxSize = radius * 0.5f, MinSize = 12, Color = fg, Highlight = fg, Upper = true, Align = SKTextAlign.Center, LineHeight = 1.0f, MaxLines = 3 };
        var l = TextLayout.Fit(text, box, style, fonts);
        TextLayout.Draw(c, l, box.Left, center.Y - l.Height / 2, box.Width);
        c.Restore();
    }

    /// <summary>Draws an image inside a rect (contain) aligned at the bottom-center; returns the actual drawn rect.</summary>
    public static SKRect ImageContain(SKCanvas c, SKImage img, SKRect area, float alignY = 1f, SKPaint? paint = null)
    {
        var s = Math.Min(area.Width / img.Width, area.Height / img.Height);
        var w = img.Width * s;
        var h = img.Height * s;
        var x = area.Left + (area.Width - w) / 2;
        var y = area.Top + (area.Height - h) * alignY;
        var dst = SKRect.Create(x, y, w, h);
        c.DrawImage(img, dst, ImageOps.HighQuality, paint);
        return dst;
    }

    public static void ImageCover(SKCanvas c, SKImage img, SKRect area)
    {
        var s = Math.Max(area.Width / img.Width, area.Height / img.Height);
        var w = img.Width * s;
        var h = img.Height * s;
        var dst = SKRect.Create(area.MidX - w / 2, area.MidY - h / 2, w, h);
        c.Save();
        c.ClipRect(area);
        c.DrawImage(img, dst, ImageOps.HighQuality);
        c.Restore();
    }

    /// <summary>
    /// Product placement with a soft contact shadow (cut-out) or on a white card (non-white packshots).
    /// The product pixels are the official image – never redrawn, recoloured or generated.
    /// </summary>
    public static SKRect Product(SKCanvas c, SKImage img, bool isCutout, SKRect area, float alignY = 1f, float rotation = 0, bool forceCard = false)
    {
        if (!isCutout || forceCard)
        {
            var s = Math.Min(area.Width / img.Width, area.Height / img.Height);
            var w = img.Width * s;
            var h = img.Height * s;
            var rect = SKRect.Create(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) * alignY, w, h);
            c.Save();
            if (rotation != 0) c.RotateDegrees(rotation, rect.MidX, rect.MidY);
            Card(c, rect, SKColors.White, Math.Min(w, h) * 0.06f, 0.25f);
            c.Save();
            using var clip = new SKRoundRect(rect, Math.Min(w, h) * 0.06f);
            c.ClipRoundRect(clip, SKClipOperation.Intersect, antialias: true);
            c.DrawImage(img, rect, ImageOps.HighQuality);
            c.Restore();
            c.Restore();
            return rect;
        }

        var sc = Math.Min(area.Width / img.Width, area.Height / img.Height);
        var dw = img.Width * sc;
        var dh = img.Height * sc;
        var dst = SKRect.Create(area.Left + (area.Width - dw) / 2, area.Top + (area.Height - dh) * alignY, dw, dh);
        c.Save();
        if (rotation != 0) c.RotateDegrees(rotation, dst.MidX, dst.MidY);
        // contact shadow
        using (var sh = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 90), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, dw * 0.05f) })
            c.DrawOval(new SKRect(dst.Left + dw * 0.12f, dst.Bottom - dh * 0.035f, dst.Right - dw * 0.12f, dst.Bottom + dh * 0.035f), sh);
        // soft drop shadow following the silhouette
        using (var ds = new SKPaint { ImageFilter = SKImageFilter.CreateDropShadowOnly(0, dh * 0.02f, dw * 0.03f, dw * 0.03f, new SKColor(0, 0, 0, 70)) })
            c.DrawImage(img, dst, ImageOps.HighQuality, ds);
        c.DrawImage(img, dst, ImageOps.HighQuality);
        c.Restore();
        return dst;
    }

    public static SKRect Logo(SKCanvas c, SKImage? logo, float x, float y, float height, bool alignRight = false)
    {
        if (logo is null) return SKRect.Empty;
        var w = logo.Width * (height / logo.Height);
        var left = alignRight ? x - w : x;
        var dst = SKRect.Create(left, y, w, height);
        c.DrawImage(logo, dst, ImageOps.HighQuality);
        return dst;
    }

    // ------------------------------------------------------------------ icons (simple vector shapes)

    private static void DrawShape(SKCanvas c, SKPathBuilder shape, SKPaint paint)
    {
        using var path = shape.Detach();
        c.DrawPath(path, paint);
    }

    public static void IconBookmark(SKCanvas c, SKRect r, SKColor color, float stroke)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = stroke, StrokeJoin = SKStrokeJoin.Round };
        using var path = new SKPathBuilder();
        path.MoveTo(r.Left, r.Top + stroke);
        path.LineTo(r.Right, r.Top + stroke);
        path.LineTo(r.Right, r.Bottom);
        path.LineTo(r.MidX, r.Bottom - r.Height * 0.28f);
        path.LineTo(r.Left, r.Bottom);
        path.Close();
        DrawShape(c, path, p);
    }

    public static void IconSend(SKCanvas c, SKRect r, SKColor color, float stroke)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = stroke, StrokeJoin = SKStrokeJoin.Round };
        using var path = new SKPathBuilder();
        path.MoveTo(r.Left, r.Top + r.Height * 0.1f);
        path.LineTo(r.Right, r.Top);
        path.LineTo(r.Left + r.Width * 0.62f, r.Bottom);
        path.LineTo(r.Left + r.Width * 0.45f, r.Top + r.Height * 0.52f);
        path.Close();
        path.MoveTo(r.Left + r.Width * 0.45f, r.Top + r.Height * 0.52f);
        path.LineTo(r.Right, r.Top);
        DrawShape(c, path, p);
    }

    public static void IconComment(SKCanvas c, SKRect r, SKColor color, float stroke)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = stroke, StrokeJoin = SKStrokeJoin.Round };
        using var path = new SKPathBuilder();
        var body = new SKRect(r.Left, r.Top, r.Right, r.Bottom - r.Height * 0.12f);
        path.AddOval(body);
        DrawShape(c, path, p);
        using var tail = new SKPathBuilder();
        tail.MoveTo(r.Left + r.Width * 0.18f, body.Bottom - r.Height * 0.14f);
        tail.LineTo(r.Left + r.Width * 0.05f, r.Bottom);
        tail.LineTo(r.Left + r.Width * 0.38f, body.Bottom - r.Height * 0.04f);
        DrawShape(c, tail, p);
    }

    public static void IconCheck(SKCanvas c, SKPoint center, float size, SKColor bg, SKColor fg)
    {
        using var bp = new SKPaint { IsAntialias = true, Color = bg };
        c.DrawCircle(center, size / 2, bp);
        using var p = new SKPaint { IsAntialias = true, Color = fg, Style = SKPaintStyle.Stroke, StrokeWidth = size * 0.12f, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        using var path = new SKPathBuilder();
        path.MoveTo(center.X - size * 0.22f, center.Y + size * 0.02f);
        path.LineTo(center.X - size * 0.05f, center.Y + size * 0.18f);
        path.LineTo(center.X + size * 0.24f, center.Y - size * 0.16f);
        DrawShape(c, path, p);
    }

    public static void Arrow(SKCanvas c, SKPoint from, float length, SKColor color, float stroke)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        c.DrawLine(from.X, from.Y, from.X + length, from.Y, p);
        using var head = new SKPathBuilder();
        head.MoveTo(from.X + length - stroke * 3.2f, from.Y - stroke * 3.2f);
        head.LineTo(from.X + length, from.Y);
        head.LineTo(from.X + length - stroke * 3.2f, from.Y + stroke * 3.2f);
        DrawShape(c, head, p);
    }

    public static void Star(SKCanvas c, SKPoint center, float r, SKColor color, float rotation = 0)
    {
        using var p = new SKPaint { IsAntialias = true, Color = color };
        using var path = new SKPathBuilder();
        for (int i = 0; i < 8; i++)
        {
            var angle = (Math.PI / 4) * i + rotation * Math.PI / 180;
            var rad = i % 2 == 0 ? r : r * 0.28f;
            var pt = new SKPoint(center.X + (float)(Math.Cos(angle) * rad), center.Y + (float)(Math.Sin(angle) * rad));
            if (i == 0) path.MoveTo(pt); else path.LineTo(pt);
        }
        path.Close();
        DrawShape(c, path, p);
    }
}
