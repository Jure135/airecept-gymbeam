using System.Globalization;
using SkiaSharp;

namespace AiRecept.Rendering;

public sealed class TextStyle
{
    public int Weight { get; init; } = 700;
    public float MaxSize { get; init; } = 64;
    public float MinSize { get; init; } = 22;
    public SKColor Color { get; init; } = SKColors.White;
    /// <summary>Colour for **highlighted** words.</summary>
    public SKColor Highlight { get; init; } = SKColors.White;
    /// <summary>If set, highlighted words get a rounded "marker" box in this colour.</summary>
    public SKColor? Marker { get; init; }
    public float LineHeight { get; init; } = 1.12f;
    public bool Upper { get; init; }
    public SKTextAlign Align { get; init; } = SKTextAlign.Left;
    /// <summary>Letter spacing in em (e.g. -0.02 tightens big headlines).</summary>
    public float Tracking { get; init; }
    public int MaxLines { get; init; } = 99;
    /// <summary>Text counts as "large" for WCAG contrast (≥ ~3.0 required instead of 4.5).</summary>
    public bool Large { get; init; }
}

public sealed class TextRun
{
    public string Text { get; init; } = "";
    public bool Highlight { get; init; }
    public float X { get; set; }
    public float Width { get; set; }
}

public sealed class TextLine
{
    public List<TextRun> Runs { get; } = new();
    public float Width { get; set; }
}

public sealed class TextLayoutResult
{
    public float FontSize { get; set; }
    public List<TextLine> Lines { get; } = new();
    public float Height { get; set; }
    public float MaxLineWidth { get; set; }
    public bool Overflow { get; set; }
    public bool Truncated { get; set; }
    public required TextStyle Style { get; init; }
    public required SKTypeface Typeface { get; init; }
    public float CapHeight { get; set; }
    public float LineAdvance { get; set; }
}

/// <summary>
/// Minimal rich-text engine: **highlight** markup, greedy word wrap, auto-fit (largest size that fits),
/// letter spacing and ellipsis on overflow. Croatian casing rules for uppercase headlines.
/// </summary>
public static class TextLayout
{
    /// <summary>Horizontal padding of the marker box (em).</summary>
    private const float MarkerPad = 0.16f;

    private static readonly CultureInfo Hr = CultureInfo.GetCultureInfo("hr-HR");

    public static TextLayoutResult Fit(string text, SKRect box, TextStyle style, FontSet fonts)
    {
        var tf = fonts.Get(style.Weight);
        float lo = style.MinSize, hi = style.MaxSize;
        var best = LayoutAt(text, lo, box.Width, style, tf);
        if (best.Overflow || best.Height > box.Height || best.Lines.Count > style.MaxLines)
        {
            // even the minimum size does not fit → truncate lines that do not fit
            return Truncate(best, box, style, tf, text);
        }
        for (int i = 0; i < 18; i++)
        {
            var mid = (lo + hi) / 2;
            var l = LayoutAt(text, mid, box.Width, style, tf);
            if (!l.Overflow && l.Height <= box.Height && l.Lines.Count <= style.MaxLines) { best = l; lo = mid; }
            else hi = mid;
            if (hi - lo < 0.5f) break;
        }
        return Balanced(best, text, box.Width, style, tf);
    }

    /// <summary>Same size and number of lines, but as narrow as possible: even lines, no single word left on the last one.</summary>
    private static TextLayoutResult Balanced(TextLayoutResult layout, string text, float width, TextStyle style, SKTypeface tf)
    {
        if (layout.Lines.Count is < 2 or > 4) return layout;
        float lo = width * 0.4f, hi = width;
        for (int i = 0; i < 12; i++)
        {
            var mid = (lo + hi) / 2;
            var narrower = LayoutAt(text, layout.FontSize, mid, style, tf);
            if (!narrower.Overflow && narrower.Lines.Count <= layout.Lines.Count) (layout, hi) = (narrower, mid);
            else lo = mid;
        }
        return layout;
    }

    public static TextLayoutResult LayoutAt(string text, float size, float maxWidth, TextStyle style, SKTypeface tf)
    {
        using var font = new SKFont(tf, size);
        var result = new TextLayoutResult { FontSize = size, Style = style, Typeface = tf };
        var metrics = font.Metrics;
        result.CapHeight = metrics.CapHeight > 0 ? metrics.CapHeight : size * 0.72f;
        result.LineAdvance = size * style.LineHeight;
        var space = Measure(font, " ", style.Tracking * size);
        var src = style.Upper ? UpperKeepMarkup(text) : text;

        foreach (var paragraph in src.Replace("\r", "").Split('\n'))
        {
            var line = new TextLine();
            foreach (var (word, hl, glue) in Tokens(KeepUnitsTogether(paragraph)))
            {
                var w = Measure(font, word, style.Tracking * size);
                if (w > maxWidth) result.Overflow = true;
                // the marker box reaches beyond its word: keep glued punctuation and neighbouring words clear of it
                var markerEdge = style.Marker is not null && line.Runs.Count > 0 && line.Runs[^1].Highlight != hl;
                var gap = glue ? (markerEdge ? size * MarkerPad * 1.15f : 0) : markerEdge ? space + size * MarkerPad * 0.6f : space;
                var needed = line.Runs.Count == 0 ? w : line.Width + gap + w;
                if (needed > maxWidth && line.Runs.Count > 0)
                {
                    if (!glue)
                    {
                        result.Lines.Add(line);
                        line = new TextLine();
                        needed = w;
                    }
                    else if (line.Runs.Count > 1)
                    {
                        // glued punctuation must stay with its word: move that word to the next line too
                        var prev = line.Runs[^1];
                        line.Runs.RemoveAt(line.Runs.Count - 1);
                        line.Width = line.Runs.Count == 0 ? 0 : line.Runs[^1].X + line.Runs[^1].Width;
                        result.Lines.Add(line);
                        line = new TextLine();
                        prev.X = 0;
                        line.Runs.Add(prev);
                        line.Width = prev.Width;
                        needed = prev.Width + gap + w;
                    }
                    else result.Overflow = true;
                }
                var x = line.Runs.Count == 0 ? 0 : line.Width + gap;
                line.Runs.Add(new TextRun { Text = word, Highlight = hl, X = x, Width = w });
                line.Width = needed;
            }
            result.Lines.Add(line);
            if (line.Width > maxWidth + 0.5f) result.Overflow = true;
        }

        result.MaxLineWidth = result.Lines.Count == 0 ? 0 : result.Lines.Max(l => l.Width);
        result.Height = result.Lines.Count == 0 ? 0 : result.CapHeight + (result.Lines.Count - 1) * result.LineAdvance + size * 0.22f;
        return result;
    }

    private static TextLayoutResult Truncate(TextLayoutResult l, SKRect box, TextStyle style, SKTypeface tf, string text)
    {
        l.Overflow = true;
        var maxLines = Math.Max(1, Math.Min(style.MaxLines, (int)((box.Height - l.CapHeight) / l.LineAdvance) + 1));
        if (l.Lines.Count > maxLines)
        {
            l.Lines.RemoveRange(maxLines, l.Lines.Count - maxLines);
            var last = l.Lines[^1];
            if (last.Runs.Count > 0)
            {
                var r = last.Runs[^1];
                last.Runs[^1] = new TextRun { Text = r.Text.TrimEnd('.', ',') + "…", Highlight = r.Highlight, X = r.X, Width = r.Width };
            }
            l.Truncated = true;
        }
        l.Height = l.CapHeight + (l.Lines.Count - 1) * l.LineAdvance + l.FontSize * 0.22f;
        return l;
    }

    /// <summary>Draws the layout with its top-left at (x, top) inside a box of the given width.</summary>
    public static SKRect Draw(SKCanvas canvas, TextLayoutResult l, float x, float top, float boxWidth)
    {
        using var font = new SKFont(l.Typeface, l.FontSize) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
        using var paint = new SKPaint { IsAntialias = true, Color = l.Style.Color };
        using var hlPaint = new SKPaint { IsAntialias = true, Color = l.Style.Highlight };
        using var markerPaint = new SKPaint { IsAntialias = true, Color = l.Style.Marker ?? SKColors.Transparent };
        var tracking = l.Style.Tracking * l.FontSize;

        float minX = float.MaxValue, maxX = float.MinValue;
        for (int i = 0; i < l.Lines.Count; i++)
        {
            var line = l.Lines[i];
            var baseline = top + l.CapHeight + i * l.LineAdvance;
            var offset = l.Style.Align switch
            {
                SKTextAlign.Center => (boxWidth - line.Width) / 2,
                SKTextAlign.Right => boxWidth - line.Width,
                _ => 0,
            };
            minX = Math.Min(minX, x + offset);
            maxX = Math.Max(maxX, x + offset + line.Width);

            // marker boxes behind highlighted words (merge consecutive highlighted runs)
            if (l.Style.Marker is not null)
            {
                int j = 0;
                while (j < line.Runs.Count)
                {
                    if (!line.Runs[j].Highlight) { j++; continue; }
                    var start = line.Runs[j];
                    var end = start;
                    while (j + 1 < line.Runs.Count && line.Runs[j + 1].Highlight) end = line.Runs[++j];
                    var padX = l.FontSize * MarkerPad;
                    var rect = new SKRect(x + offset + start.X - padX, baseline - l.CapHeight - l.FontSize * 0.10f,
                        x + offset + end.X + end.Width + padX, baseline + l.FontSize * 0.14f);
                    canvas.DrawRoundRect(rect, l.FontSize * 0.14f, l.FontSize * 0.14f, markerPaint);
                    j++;
                }
            }

            foreach (var run in line.Runs)
                DrawTracked(canvas, run.Text, x + offset + run.X, baseline, font, run.Highlight ? hlPaint : paint, tracking);
        }
        return l.Lines.Count == 0 ? SKRect.Empty : new SKRect(minX, top, maxX, top + l.Height);
    }

    public static float Measure(SKFont font, string text, float trackingPx)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return font.MeasureText(text) + trackingPx * Math.Max(0, text.Length - 1);
    }

    private static void DrawTracked(SKCanvas canvas, string text, float x, float baseline, SKFont font, SKPaint paint, float trackingPx)
    {
        if (Math.Abs(trackingPx) < 0.01f)
        {
            canvas.DrawText(text, x, baseline, SKTextAlign.Left, font, paint);
            return;
        }
        // per-glyph positioning (Skia's simple text path has no kerning either, so quality is identical)
        var cx = x;
        var e = StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            var g = e.GetTextElement();
            canvas.DrawText(g, cx, baseline, SKTextAlign.Left, font, paint);
            cx += font.MeasureText(g) + trackingPx;
        }
    }

    /// <summary>
    /// Splits a paragraph into (word, highlighted, glue) tokens using **markup**. "glue" = the token follows the
    /// previous one without a space (e.g. the "?" in "**birate**?").
    /// </summary>
    public static IEnumerable<(string Word, bool Highlight, bool Glue)> Tokens(string paragraph)
    {
        var parts = paragraph.Split("**");
        for (int i = 0; i < parts.Length; i++)
        {
            var hl = i % 2 == 1;
            var part = parts[i];
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // glue only when there is no space on either side of the ** boundary (e.g. "**birate**?")
            var prev = i > 0 ? parts[i - 1] : "";
            var touches = i > 0 && prev.Length > 0 && !char.IsWhiteSpace(prev[^1]) && part.Length > 0 && !char.IsWhiteSpace(part[0]);
            for (int j = 0; j < words.Length; j++)
                yield return (words[j], hl, j == 0 && touches);
        }
    }

    public static string StripMarkup(string s) => (s ?? "").Replace("**", "");

    private static readonly System.Text.RegularExpressions.Regex NumberUnitRx =
        new(@"(?<=\d) (?=(g|kg|mg|ml|l|%|€|EUR|kcal|kJ|IU|mjeric\w*|kom)\b|€)", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static readonly System.Text.RegularExpressions.Regex OneLetterWordRx =
        new(@"(?<=(?:^|\s))([aiouks]) (?=[^\s*])", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Non-breaking spaces: between a number and its unit ("2 kg" never splits across lines) and after one-letter
    /// words (Croatian typography does not leave "i", "u", "s"… at the end of a line).
    /// </summary>
    public static string KeepUnitsTogether(string s) =>
        OneLetterWordRx.Replace(NumberUnitRx.Replace(s ?? "", " "), "$1 ");

    private static string UpperKeepMarkup(string s) => UpperSmart(s);

    private static readonly System.Text.RegularExpressions.Regex UnitRx =
        new(@"(?<=\d)(\s?)(KG|MG|ML|G|L|KCAL|KJ|IU)\b", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Croatian uppercase that keeps SI units lowercase after numbers ("30 g", not "30 G" – G would mean giga).</summary>
    public static string UpperSmart(string s) =>
        UnitRx.Replace((s ?? "").ToUpper(Hr), m => m.Groups[1].Value + (m.Groups[2].Value is "KCAL" or "KJ" or "IU" ? m.Groups[2].Value.Replace("KCAL", "kcal").Replace("KJ", "kJ") : m.Groups[2].Value.ToLowerInvariant()));
}
