using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>
/// One labelled overview image of many assets ("A3 · P1 · 1200×1200"). Sending one contact sheet to a
/// vision model is far cheaper than 20 separate images and lets it pick assets by ID reliably.
/// </summary>
public static class ContactSheet
{
    public sealed record Item(string Path, string Label, string SubLabel);

    public static void Build(IReadOnlyList<Item> items, string outPath, FontSet fonts, int columns = 4, int cell = 300)
    {
        if (items.Count == 0) return;
        const int labelH = 58, pad = 14;
        int rows = (int)Math.Ceiling(items.Count / (double)columns);
        int w = columns * cell + (columns + 1) * pad;
        int h = rows * (cell + labelH) + (rows + 1) * pad;

        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(0xEE, 0xEE, 0xEE));

        using var labelFont = new SKFont(fonts.Get(700), 22);
        using var subFont = new SKFont(fonts.Get(500), 15);
        using var textPaint = new SKPaint { Color = new SKColor(0x1A, 0x1A, 0x1A), IsAntialias = true };
        using var subPaint = new SKPaint { Color = new SKColor(0x55, 0x55, 0x55), IsAntialias = true };
        using var cardPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };

        for (int i = 0; i < items.Count; i++)
        {
            int col = i % columns, row = i / columns;
            float x = pad + col * (cell + pad);
            float y = pad + row * (cell + labelH + pad);
            var cellRect = new SKRect(x, y, x + cell, y + cell + labelH);
            canvas.DrawRoundRect(cellRect, 10, 10, cardPaint);

            try
            {
                using var bmp = ImageOps.Load(items[i].Path);
                using var img = SKImage.FromBitmap(bmp);
                var scale = Math.Min((cell - 16f) / bmp.Width, (cell - 16f) / bmp.Height);
                var dw = bmp.Width * scale;
                var dh = bmp.Height * scale;
                var dst = SKRect.Create(x + (cell - dw) / 2, y + (cell - dh) / 2, dw, dh);
                DrawChecker(canvas, dst);
                canvas.DrawImage(img, dst, ImageOps.HighQuality);
            }
            catch (Exception)
            {
                canvas.DrawText("(nije moguće učitati)", x + 20, y + cell / 2f, SKTextAlign.Left, subFont, subPaint);
            }

            canvas.DrawText(items[i].Label, x + 12, y + cell + 24, SKTextAlign.Left, labelFont, textPaint);
            canvas.DrawText(Ellipsize(items[i].SubLabel, subFont, cell - 24), x + 12, y + cell + 46, SKTextAlign.Left, subFont, subPaint);
        }

        ImageOps.SavePng(surface, outPath);
    }

    private static void DrawChecker(SKCanvas canvas, SKRect r)
    {
        using var light = new SKPaint { Color = new SKColor(0xF7, 0xF7, 0xF7) };
        using var dark = new SKPaint { Color = new SKColor(0xE4, 0xE4, 0xE4) };
        canvas.Save();
        canvas.ClipRect(r);
        const float s = 12;
        for (float yy = r.Top; yy < r.Bottom; yy += s)
        for (float xx = r.Left; xx < r.Right; xx += s)
            canvas.DrawRect(xx, yy, s, s, ((int)((xx - r.Left) / s + (yy - r.Top) / s) % 2 == 0) ? light : dark);
        canvas.Restore();
    }

    private static string Ellipsize(string s, SKFont font, float maxWidth)
    {
        if (font.MeasureText(s) <= maxWidth) return s;
        while (s.Length > 3 && font.MeasureText(s + "…") > maxWidth) s = s[..^1];
        return s + "…";
    }
}
