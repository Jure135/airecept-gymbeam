using System.Text.RegularExpressions;
using System.Xml.Linq;
using AiRecept.Core;
using AiRecept.Rendering;
using SkiaSharp;
using Svg.Skia;

namespace AiRecept.Research;

/// <summary>Downloads the brand's web font from Google Fonts (if the site uses one) – same typography as the brand.</summary>
public static class GoogleFonts
{
    public static async Task<Dictionary<string, string>> DownloadAsync(
        WebFetcher web, string family, int[] weights, string destDir, Logger log, CancellationToken ct)
    {
        var result = new Dictionary<string, string>();
        Directory.CreateDirectory(destDir);
        var fam = family.Replace(' ', '+');

        async Task<string> Css(IEnumerable<int> ws)
        {
            var url = $"https://fonts.googleapis.com/css2?family={fam}:wght@{string.Join(";", ws)}&display=swap";
            // A non-browser user agent makes Google Fonts return TrueType (TTF) URLs, which every renderer supports.
            var r = await web.GetTextAsync(url, ct, userAgent: "curl/8.4.0");
            return r.Ok ? r.Body : "";
        }

        var css = await Css(weights);
        var blocks = new List<string>();
        if (css.Length > 0) blocks.Add(css);
        else
        {
            foreach (var w in weights)
            {
                var single = await Css(new[] { w });
                if (single.Length > 0) blocks.Add(single);
            }
        }

        foreach (var block in blocks)
        foreach (Match m in Regex.Matches(block, @"@font-face\s*\{(?<b>[^}]*)\}"))
        {
            var b = m.Groups["b"].Value;
            var style = Regex.Match(b, @"font-style:\s*(\w+)").Groups[1].Value;
            if (style is not ("" or "normal")) continue;
            var weight = Regex.Match(b, @"font-weight:\s*(\d+)").Groups[1].Value;
            var src = Regex.Match(b, @"url\((?<u>[^)]+)\)").Groups["u"].Value.Trim('"', '\'');
            if (weight.Length == 0 || src.Length == 0 || result.ContainsKey(weight)) continue;
            var ext = src.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ? ".ttf" : Path.GetExtension(new Uri(src).AbsolutePath);
            var file = Path.Combine(destDir, $"{Files.SafeName(family)}-{weight}{ext}");
            if (await web.DownloadAsync(src, file, ct)) result[weight] = file;
        }

        if (result.Count > 0)
        {
            // licence travels with the font files (SIL OFL requires it when the fonts are redistributed)
            var slug = family.ToLowerInvariant().Replace(" ", "");
            foreach (var url in new[] { $"https://raw.githubusercontent.com/google/fonts/main/ofl/{slug}/OFL.txt",
                                         $"https://raw.githubusercontent.com/google/fonts/main/apache/{slug}/LICENSE.txt" })
                if (await web.DownloadAsync(url, Path.Combine(destDir, Path.GetFileName(new Uri(url).AbsolutePath)), ct)) break;
        }

        log.Info(result.Count > 0
            ? $"Font '{family}' preuzet s Google Fonts: težine {string.Join(", ", result.Keys.OrderBy(k => k))}."
            : $"Font '{family}' nije dostupan na Google Fonts – koristit će se sistemski font.");
        return result;
    }
}

/// <summary>Logo rasterisation (SVG → PNG in dark/light variants) and brand-mark extraction.</summary>
public static class LogoTools
{
    public static bool RasterizeSvg(string svgPath, string pngPath, int targetHeight, string? recolorHex = null, bool firstPathOnly = false)
    {
        try
        {
            var text = Files.ReadText(svgPath);
            if (recolorHex is not null) text = Recolor(text, recolorHex);
            if (firstPathOnly) text = KeepFirstPath(text);

            using var svg = new SKSvg();
            using var picture = svg.FromSvg(text);
            if (picture is null) return false;
            var b = picture.CullRect;
            if (b.Width <= 0 || b.Height <= 0) return false;

            var scale = targetHeight / b.Height;
            var w = (int)Math.Ceiling(b.Width * scale);
            using var bmp = new SKBitmap(new SKImageInfo(w, targetHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Scale(scale);
                canvas.Translate(-b.Left, -b.Top);
                canvas.DrawPicture(picture);
            }
            using var trimmed = Trim(bmp);
            ImageOps.SavePng(trimmed, pngPath);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Replaces every fill/stroke colour (except none/transparent) with one colour – e.g. a white logo for dark backgrounds.</summary>
    public static string Recolor(string svg, string hex)
    {
        svg = Regex.Replace(svg, @"(fill|stroke)=""(?!none|transparent|url)[^""]*""", m => $"{m.Groups[1].Value}=\"{hex}\"");
        svg = Regex.Replace(svg, @"(fill|stroke)\s*:\s*(?!none|transparent|url)[^;""']+", m => $"{m.Groups[1].Value}:{hex}");
        return svg;
    }

    /// <summary>Keeps only the first &lt;path&gt; (for word marks this is usually the initial letter – a usable brand glyph).</summary>
    public static string KeepFirstPath(string svg)
    {
        var doc = XDocument.Parse(svg);
        var paths = doc.Descendants().Where(e => e.Name.LocalName == "path").ToList();
        foreach (var p in paths.Skip(1)) p.Remove();
        return doc.ToString();
    }

    /// <summary>
    /// Extracts the light glyph from a square favicon/app icon (e.g. white "GB" on orange) as a white mask on
    /// transparent background – used as a large, subtle watermark exactly like the brand's own promo graphics.
    /// </summary>
    public static bool ExtractMarkFromIcon(string iconPath, string pngPath)
    {
        try
        {
            using var src = ImageOps.Load(iconPath);
            var counts = new Dictionary<SKColor, int>();
            for (int y = 0; y < src.Height; y += 4)
            for (int x = 0; x < src.Width; x += 4)
            {
                var c = src.GetPixel(x, y);
                var q = new SKColor((byte)(c.Red & 0xF0), (byte)(c.Green & 0xF0), (byte)(c.Blue & 0xF0));
                counts[q] = counts.GetValueOrDefault(q) + 1;
            }
            var bgq = counts.OrderByDescending(kv => kv.Value).First().Key;
            double bgLum = ImageOps.Luminance(bgq);

            using var mask = new SKBitmap(new SKImageInfo(src.Width, src.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            int found = 0;
            for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
            {
                var c = src.GetPixel(x, y);
                double lum = ImageOps.Luminance(c);
                double t = Math.Clamp((lum - bgLum) / Math.Max(0.15, 1 - bgLum), 0, 1);
                var a = (byte)(t * c.Alpha);
                if (a > 30) found++;
                mask.SetPixel(x, y, new SKColor(255, 255, 255, a));
            }
            if (found < src.Width * src.Height * 0.02) return false;
            using var trimmed = Trim(mask);
            ImageOps.SavePng(trimmed, pngPath);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static SKBitmap Trim(SKBitmap bmp, byte alphaThreshold = 10)
    {
        int minX = bmp.Width, minY = bmp.Height, maxX = -1, maxY = -1;
        for (int y = 0; y < bmp.Height; y++)
        for (int x = 0; x < bmp.Width; x++)
        {
            if (bmp.GetPixel(x, y).Alpha <= alphaThreshold) continue;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }
        if (maxX < 0) return bmp.Copy();
        var rect = new SKRectI(minX, minY, maxX + 1, maxY + 1);
        var sub = new SKBitmap();
        bmp.ExtractSubset(sub, rect);
        var copy = sub.Copy();
        sub.Dispose();
        return copy;
    }
}
