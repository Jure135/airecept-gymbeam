using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>Pixel-level helpers: decoding, product cut-outs, colour analysis, contrast, LLM image prep.</summary>
public static class ImageOps
{
    /// <summary>Bump when the cut-out algorithm changes – cached cut-outs of older versions are then ignored.</summary>
    public const int CutoutVersion = 2;

    public static readonly SKSamplingOptions HighQuality = new(SKCubicResampler.Mitchell);

    public static SKBitmap Load(string path)
    {
        using var data = SKData.Create(path) ?? throw new FileNotFoundException(path);
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException($"Unsupported image: {path}");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var bmp = new SKBitmap(info);
        var result = codec.GetPixels(info, bmp.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            throw new InvalidDataException($"Cannot decode {path}: {result}");
        return bmp;
    }

    public static void SavePng(SKBitmap bmp, string path)
    {
        using var img = SKImage.FromBitmap(bmp);
        Save(img, SKEncodedImageFormat.Png, 100, path);
    }

    public static void SavePng(SKSurface surface, string path)
    {
        using var img = surface.Snapshot();
        Save(img, SKEncodedImageFormat.Png, 100, path);
    }

    public static void SaveJpeg(SKBitmap bmp, string path, int quality = 90)
    {
        using var img = SKImage.FromBitmap(bmp);
        Save(img, SKEncodedImageFormat.Jpeg, quality, path);
    }

    /// <summary>The file appears only when it is complete (slides and cut-outs are reused by later runs).</summary>
    private static void Save(SKImage img, SKEncodedImageFormat format, int quality, string path)
    {
        using var data = img.Encode(format, quality);
        Core.Files.WriteBytesAtomic(path, data.ToArray());
    }

    public static SKBitmap Resize(SKBitmap src, int width, int height)
    {
        var dst = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(dst);
        canvas.Clear(SKColors.Transparent);
        using var img = SKImage.FromBitmap(src);
        canvas.DrawImage(img, new SKRect(0, 0, width, height), HighQuality);
        return dst;
    }

    /// <summary>Downscale + re-encode an image for a vision request (smaller, cheaper, same information).</summary>
    public static (byte[] Bytes, string MediaType) PrepareForLlm(string path, int maxEdge)
    {
        using var bmp = Load(path);
        var scale = Math.Min(1.0, (double)maxEdge / Math.Max(bmp.Width, bmp.Height));
        var w = Math.Max(1, (int)Math.Round(bmp.Width * scale));
        var h = Math.Max(1, (int)Math.Round(bmp.Height * scale));
        using var resized = scale < 1.0 ? Resize(bmp, w, h) : bmp.Copy();
        bool hasAlpha = HasTransparency(resized);
        using var img = SKImage.FromBitmap(resized);
        using var data = hasAlpha ? img.Encode(SKEncodedImageFormat.Png, 100) : img.Encode(SKEncodedImageFormat.Jpeg, 88);
        return (data.ToArray(), hasAlpha ? "image/png" : "image/jpeg");
    }

    public static bool HasTransparency(SKBitmap bmp)
    {
        if (bmp.AlphaType == SKAlphaType.Opaque) return false;
        for (int y = 0; y < bmp.Height; y += 4)
        for (int x = 0; x < bmp.Width; x += 4)
            if (bmp.GetPixel(x, y).Alpha < 250) return true;
        return false;
    }

    /// <summary>True when ≥ 92 % of border pixels are near-white → safe to cut out.</summary>
    public static bool HasWhiteBackground(SKBitmap bmp, int tolerance = 18)
    {
        int total = 0, white = 0;
        void Check(int x, int y)
        {
            var c = bmp.GetPixel(x, y);
            total++;
            if (c.Alpha < 20 || (255 - Math.Min(c.Red, Math.Min(c.Green, c.Blue))) <= tolerance) white++;
        }
        int stepX = Math.Max(1, bmp.Width / 200), stepY = Math.Max(1, bmp.Height / 200);
        for (int x = 0; x < bmp.Width; x += stepX) { Check(x, 0); Check(x, bmp.Height - 1); }
        for (int y = 0; y < bmp.Height; y += stepY) { Check(0, y); Check(bmp.Width - 1, y); }
        return total > 0 && white >= total * 0.92;
    }

    /// <summary>
    /// Removes a white studio background (product packshots). Two-pass flood fill:
    /// 1) strict pass with a threshold adapted to the border noise (PNG renders: background is exactly 255,
    ///    so light-grey labels are never eaten; JPEGs: a little more tolerance);
    /// 2) lenient pass that also reaches light floor shadows/reflections – such regions are removed only if
    ///    they sit at the bottom of the object (a floor shadow), otherwise they are kept (e.g. a white label).
    /// Then JPEG halos and specks are cleaned and the grey floor shadow under coloured packaging becomes a
    /// translucent shadow. Rim pixels get a matte-style alpha with colour decontamination. Product pixels are
    /// never repainted, so packaging, label and logo stay exactly as on the official image.
    /// </summary>
    public static SKBitmap CutOutWhiteBackground(SKBitmap src, int feather = 2)
    {
        int w = src.Width, h = src.Height;
        var px = new SKColor[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = src.GetPixel(x, y);

        // distance from white (0 = pure white)
        var dist = new byte[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            dist[i] = c.Alpha < 16 ? (byte)0 : (byte)(255 - Math.Min(c.Red, Math.Min(c.Green, c.Blue)));
        }

        // adaptive strict threshold from the noise of near-white border pixels
        var borderNoise = new List<int>();
        for (int x = 0; x < w; x++) { borderNoise.Add(dist[x]); borderNoise.Add(dist[(h - 1) * w + x]); }
        for (int y = 0; y < h; y++) { borderNoise.Add(dist[y * w]); borderNoise.Add(dist[y * w + w - 1]); }
        var nearWhite = borderNoise.Where(d => d < 40).OrderBy(d => d).ToList();
        var noise = nearWhite.Count == 0 ? 0 : nearWhite[(int)((nearWhite.Count - 1) * 0.99)];
        var strict = Math.Clamp(noise + 2, 2, 12);
        const int lenient = 26;

        bool[] Flood(int threshold, bool[]? seeds)
        {
            var mask = new bool[w * h];
            var q = new Queue<int>();
            void Seed(int i)
            {
                if (!mask[i] && dist[i] <= threshold) { mask[i] = true; q.Enqueue(i); }
            }
            if (seeds is null)
            {
                for (int x = 0; x < w; x++) { Seed(x); Seed((h - 1) * w + x); }
                for (int y = 0; y < h; y++) { Seed(y * w); Seed(y * w + w - 1); }
            }
            else
            {
                for (int i = 0; i < seeds.Length; i++) if (seeds[i]) { mask[i] = true; q.Enqueue(i); }
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int x = i % w, y = i / w;
                if (x > 0) Seed(i - 1);
                if (x < w - 1) Seed(i + 1);
                if (y > 0) Seed(i - w);
                if (y < h - 1) Seed(i + w);
            }
            return mask;
        }

        var bg = Flood(strict, null);
        var wide = Flood(lenient, bg);

        // Floor shadow / reflection: light pixels reached only by the lenient pass that lie BELOW the lowest
        // clearly-coloured ("solid") pixel of their column. Light areas inside the object (labels) stay.
        var solidBottom = new int[w];
        Array.Fill(solidBottom, -1);
        for (int i = 0; i < bg.Length; i++)
            if (!bg[i] && dist[i] > lenient) solidBottom[i % w] = Math.Max(solidBottom[i % w], i / w);
        // (A "neutral grey near the bottom = shadow" rule was tried and rejected: it removed the white powder
        //  section of a protein jar. Per-column logic is safe for labels and powder; tiny floor wedges may remain.)
        for (int i = 0; i < bg.Length; i++)
        {
            if (!wide[i] || bg[i]) continue;
            int x = i % w, y = i / w;
            if (solidBottom[x] < 0 || y > solidBottom[x]) bg[i] = true;
        }

        RemoveJpegHalo(bg, Flood(Math.Min(strict + 8, 20), bg), dist, w, h, lenient);
        RemoveSpecks(bg, w);

        // despeckle: tiny foreground islands/slivers touching the background (JPEG noise, reflections)
        for (int pass = 0; pass < 2; pass++)
        {
            var remove = new List<int>();
            for (int y = 3; y < h - 3; y++)
            for (int x = 3; x < w - 3; x++)
            {
                int i = y * w + x;
                if (bg[i]) continue;
                bool nearBg = bg[i - 1] || bg[i + 1] || bg[i - w] || bg[i + w];
                if (!nearBg) continue;
                int fg = 0;
                for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                    if (!bg[i + dy * w + dx]) fg++;
                if (fg < 16 && dist[i] <= lenient * 2) remove.Add(i);
            }
            foreach (var i in remove) bg[i] = true;
        }

        var shadow = FloorShadow(px, bg, w, h);

        // distance (in px) from each foreground pixel to the background, capped at feather+1
        var edge = new int[w * h];
        Array.Fill(edge, int.MaxValue);
        var q2 = new Queue<int>();
        for (int i = 0; i < bg.Length; i++) if (bg[i] || shadow[i]) { edge[i] = 0; q2.Enqueue(i); }
        while (q2.Count > 0)
        {
            int i = q2.Dequeue();
            if (edge[i] > feather) continue;
            int x = i % w, y = i / w;
            foreach (var n in new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1 })
            {
                if (n < 0 || edge[n] <= edge[i] + 1) continue;
                edge[n] = edge[i] + 1;
                q2.Enqueue(n);
            }
        }

        var dst = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            var c = px[i];
            if (bg[i]) { dst.SetPixel(x, y, SKColors.Transparent); continue; }
            if (shadow[i]) { dst.SetPixel(x, y, new SKColor(0, 0, 0, (byte)(255 - (c.Red + c.Green + c.Blue) / 3))); continue; }
            double a = c.Alpha / 255.0;
            if (edge[i] <= feather)
            {
                // matte-style rim: compare with the interior colour next to it (median "distance from white"
                // of pixels 3–5 px inside). A rim pixel half-way between product and white gets alpha ≈ 0.5.
                var samples = new List<int>();
                for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                    int j = yy * w + xx;
                    if (!bg[j] && edge[j] > feather + 1) samples.Add(dist[j]);
                }
                if (samples.Count > 0)
                {
                    samples.Sort();
                    double reference = samples[samples.Count / 2];
                    // interior is itself near-white (e.g. a white label) → keep the rim opaque
                    double k = reference <= strict + 3 ? 1.0 : Math.Clamp(dist[i] / reference, 0.0, 1.0);
                    a *= Math.Max(k, edge[i] == feather ? 0.6 : 0.0);
                }
                if (a is > 0.02 and < 0.999)
                {
                    var aa = a;
                    byte Un(byte v) => (byte)Math.Clamp((v - (1 - aa) * 255) / aa, 0, 255);
                    c = new SKColor(Un(c.Red), Un(c.Green), Un(c.Blue));
                }
            }
            var alpha = (byte)Math.Clamp(a * 255, 0, 255);
            dst.SetPixel(x, y, c.WithAlpha(alpha));
            if (alpha > 8)
            {
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < 0) return dst; // nothing found – return as is
        var pad = 4;
        var rect = SKRectI.Create(Math.Max(0, minX - pad), Math.Max(0, minY - pad),
            Math.Min(w, maxX + pad + 1) - Math.Max(0, minX - pad), Math.Min(h, maxY + pad + 1) - Math.Max(0, minY - pad));
        // the crop follows the product; a shadow that reaches its edge fades out instead of being cut off
        for (int y = rect.Top; y < rect.Bottom; y++)
        for (int x = rect.Left; x < rect.Right; x++)
        {
            if (!shadow[y * w + x]) continue;
            var fade = Math.Clamp(Math.Min(rect.Bottom - 1 - y, Math.Min(x - rect.Left, rect.Right - 1 - x)) / 16.0, 0, 1);
            var c = dst.GetPixel(x, y);
            dst.SetPixel(x, y, c.WithAlpha((byte)(c.Alpha * fade)));
        }
        var cropped = new SKBitmap(new SKImageInfo(rect.Width, rect.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        dst.ExtractSubset(cropped, rect);
        var copy = cropped.Copy();
        dst.Dispose();
        cropped.Dispose();
        return copy;
    }

    /// <summary>
    /// Near-white JPEG noise above the dark or coloured top edge of a product (box tops). Above a light edge (a silver
    /// lid) or between solid pixels of the same row (a specular highlight) it belongs to the product and stays.
    /// </summary>
    private static void RemoveJpegHalo(bool[] bg, bool[] halo, byte[] dist, int w, int h, int solid)
    {
        const int reach = 120;
        var top = new int[w];
        Array.Fill(top, h);
        for (int i = bg.Length - 1; i >= 0; i--)
            if (!bg[i] && dist[i] > solid) top[i % w] = i / w;
        var strong = new bool[w];
        for (int x = 0; x < w; x++)
            for (int y = top[x]; y < Math.Min(h, top[x] + 8) && !strong[x]; y++)
                strong[x] = dist[y * w + x] >= 110;
        var right = new int[w];
        for (int y = 0; y < h; y++)
        {
            int row = y * w, next = w + reach, last = -reach - 1;
            for (int x = w - 1; x >= 0; x--)
            {
                if (!bg[row + x] && dist[row + x] > solid) next = x;
                right[x] = next;
            }
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (!bg[i] && dist[i] > solid) last = x;
                if (halo[i] && strong[x] && y < top[x] && (x - last > reach || right[x] - x > reach)) bg[i] = true;
            }
        }
    }

    /// <summary>Drops detached specks: foreground islands smaller than 0.05 % of the largest one.</summary>
    private static void RemoveSpecks(bool[] bg, int w)
    {
        var label = new int[bg.Length];
        var sizes = new List<int> { 0 };
        var q = new Queue<int>();
        for (int start = 0; start < bg.Length; start++)
        {
            if (bg[start] || label[start] != 0) continue;
            int id = sizes.Count, size = 0;
            void Visit(int j)
            {
                if (bg[j] || label[j] != 0) return;
                label[j] = id;
                q.Enqueue(j);
            }
            Visit(start);
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w;
                size++;
                if (x > 0) Visit(i - 1);
                if (x < w - 1) Visit(i + 1);
                if (i >= w) Visit(i - w);
                if (i + w < bg.Length) Visit(i + w);
            }
            sizes.Add(size);
        }
        var min = sizes.Max() * 0.0005;
        for (int i = 0; i < bg.Length; i++)
            if (!bg[i] && sizes[label[i]] < min) bg[i] = true;
    }

    /// <summary>
    /// Grey floor shadow under packaging whose lower part is clearly coloured: neutral pixels in the bottom fifth,
    /// connected to the background, either with no coloured pixel below them or wedged beside a coloured edge with
    /// none above. Neutral packaging (a white jar) is left alone – there a shadow cannot be told from the product.
    /// </summary>
    private static bool[] FloorShadow(SKColor[] px, bool[] bg, int w, int h)
    {
        static int Chroma(SKColor c) => Math.Max(c.Red, Math.Max(c.Green, c.Blue)) - Math.Min(c.Red, Math.Min(c.Green, c.Blue));

        var shadow = new bool[px.Length];
        int first = Array.IndexOf(bg, false), last = Array.LastIndexOf(bg, false);
        if (first < 0) return shadow;
        int bottom = last / w, band = bottom - (int)((bottom - first / w) * 0.22);

        int product = 0, coloured = 0;
        int[] highest = new int[w], lowest = new int[w]; // coloured pixels of each column
        Array.Fill(highest, int.MaxValue);
        Array.Fill(lowest, -1);
        for (int i = first; i <= last; i++)
            if (!bg[i] && highest[i % w] == int.MaxValue && Chroma(px[i]) >= 30) highest[i % w] = i / w;
        for (int y = band; y <= bottom; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            if (bg[i]) continue;
            var chroma = Chroma(px[i]);
            product++;
            if (chroma >= 45) coloured++;
            if (chroma >= 30) lowest[x] = y;
        }
        if (coloured < product * 0.3) return shadow;

        bool BesideColour(int x, int y)
        {
            for (int d = 1; d <= 40; d++)
                if (x - d >= 0 && Chroma(px[y * w + x - d]) >= 30 || x + d < w && Chroma(px[y * w + x + d]) >= 30) return true;
            return false;
        }

        var q = new Queue<int>();
        void Visit(int x, int y)
        {
            if (x < 0 || x >= w || y < band || y > bottom) return;
            int i = y * w + x;
            if (bg[i] || shadow[i] || Chroma(px[i]) > 8) return;
            if (y <= lowest[x] && (highest[x] < y || !BesideColour(x, y))) return;
            shadow[i] = true;
            q.Enqueue(i);
        }
        for (int y = band; y <= Math.Min(h - 1, bottom + 1); y++)
        for (int x = 0; x < w; x++)
        {
            if (!bg[y * w + x]) continue;
            Visit(x - 1, y);
            Visit(x + 1, y);
            Visit(x, y - 1);
        }
        while (q.Count > 0)
        {
            int i = q.Dequeue(), x = i % w, y = i / w;
            Visit(x - 1, y);
            Visit(x + 1, y);
            Visit(x, y - 1);
            Visit(x, y + 1);
        }
        return shadow;
    }

    /// <summary>k-means (k=5) on a downsampled image → dominant colours as hex, most frequent first.</summary>
    public static List<string> DominantColors(SKBitmap bmp, int k = 5, bool ignoreWhite = true)
    {
        var samples = new List<(double r, double g, double b)>();
        int step = Math.Max(1, (int)Math.Sqrt(bmp.Width * (double)bmp.Height / 6000));
        for (int y = 0; y < bmp.Height; y += step)
        for (int x = 0; x < bmp.Width; x += step)
        {
            var c = bmp.GetPixel(x, y);
            if (c.Alpha < 128) continue;
            if (ignoreWhite && c.Red > 238 && c.Green > 238 && c.Blue > 238) continue;
            samples.Add((c.Red, c.Green, c.Blue));
        }
        if (samples.Count == 0) return new List<string>();

        var rnd = new Random(42);
        var centers = Enumerable.Range(0, k).Select(_ => samples[rnd.Next(samples.Count)]).ToArray();
        var assign = new int[samples.Count];
        for (int iter = 0; iter < 12; iter++)
        {
            for (int i = 0; i < samples.Count; i++)
            {
                double best = double.MaxValue;
                for (int c = 0; c < k; c++)
                {
                    var d = Sq(samples[i].r - centers[c].r) + Sq(samples[i].g - centers[c].g) + Sq(samples[i].b - centers[c].b);
                    if (d < best) { best = d; assign[i] = c; }
                }
            }
            for (int c = 0; c < k; c++)
            {
                var members = samples.Where((_, i) => assign[i] == c).ToList();
                if (members.Count > 0)
                    centers[c] = (members.Average(m => m.r), members.Average(m => m.g), members.Average(m => m.b));
            }
        }

        return Enumerable.Range(0, k)
            .Select(c => (center: centers[c], count: assign.Count(a => a == c)))
            .Where(t => t.count > 0)
            .OrderByDescending(t => t.count)
            .Select(t => Hex(new SKColor((byte)t.center.r, (byte)t.center.g, (byte)t.center.b)))
            .Distinct()
            .ToList();

        static double Sq(double v) => v * v;
    }

    public static string Hex(SKColor c) => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}";

    public static SKColor ParseColor(string hex, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        return SKColor.TryParse(hex.Trim(), out var c) ? c : fallback;
    }

    /// <summary>WCAG relative luminance.</summary>
    public static double Luminance(SKColor c)
    {
        static double Ch(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Ch(c.Red) + 0.7152 * Ch(c.Green) + 0.0722 * Ch(c.Blue);
    }

    public static double ContrastRatio(SKColor a, SKColor b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        var (hi, lo) = la > lb ? (la, lb) : (lb, la);
        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>Worst-case (minimum) contrast of a text colour against the pixels inside a rectangle.</summary>
    public static double MinContrastInRect(SKBitmap bmp, SKRect rect, SKColor text, double percentile = 0.10)
    {
        var r = SKRectI.Round(rect);
        r.Intersect(new SKRectI(0, 0, bmp.Width, bmp.Height));
        if (r.Width <= 0 || r.Height <= 0) return 21;
        var lums = new List<double>();
        int step = Math.Max(2, Math.Min(r.Width, r.Height) / 24);
        for (int y = r.Top; y < r.Bottom; y += step)
        for (int x = r.Left; x < r.Right; x += step)
            lums.Add(ContrastRatio(text, bmp.GetPixel(x, y)));
        if (lums.Count == 0) return 21;
        lums.Sort();
        // 10th percentile – robust against single noisy pixels
        return lums[(int)(lums.Count * percentile)];
    }
}
