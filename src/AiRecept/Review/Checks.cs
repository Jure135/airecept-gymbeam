using System.Globalization;
using System.Text.RegularExpressions;
using AiRecept.Config;
using AiRecept.Models;
using AiRecept.Rendering;

namespace AiRecept.Review;

/// <summary>One deterministic finding (code-checked, not model-judged).</summary>
public sealed class CheckIssue
{
    public string Severity { get; set; } = "major";
    public string Check { get; set; } = "";
    public int Slide { get; set; }
    public string Message { get; set; } = "";
}

public sealed class CheckResult
{
    public List<CheckIssue> Issues { get; set; } = new();
    public List<string> VerifiedNumbers { get; set; } = new();
    public List<string> StructuralNumbers { get; set; } = new();
    public int BlockerCount => Issues.Count(i => i.Severity == "blocker");
    public int MajorCount => Issues.Count(i => i.Severity == "major");
    public bool Passed => BlockerCount == 0 && MajorCount == 0;
}

/// <summary>
/// "Don't invent properties or prices": every number in the copy must exist in a verified fact, be a
/// declared calculation whose arithmetic checks out, or be a structural number (list index ≤ 10, date
/// from the brief). Risky health/absolute claims are flagged unless literally present in the facts.
/// </summary>
public static class FactGuard
{
    private static readonly Regex NumberRx = new(@"(?<![\p{L}\d])(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d+)|\.(\d{1,2})(?!\d))?", RegexOptions.Compiled);
    private static readonly Regex UnitRx = new(@"^[\s ]?(%|€|eur|kn|kg|mg|µg|mcg|ml|kcal|kj|iu|g|l)(?![\p{L}])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<(double Value, string Raw)> ExtractNumbers(string text) =>
        ExtractNumbersWithUnits(text).Select(n => (n.Value, n.Raw)).ToList();

    /// <summary>Numbers with the unit written right after them ("" if none). "-30 %" and "30 g" are different claims.</summary>
    public static List<(double Value, string Raw, string Unit)> ExtractNumbersWithUnits(string text)
    {
        var list = new List<(double, string, string)>();
        text ??= "";
        foreach (Match m in NumberRx.Matches(text))
        {
            var intPart = m.Groups[1].Value.Replace(".", "");
            var dec = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : "";
            var s = dec.Length > 0 ? $"{intPart}.{dec}" : intPart;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) continue;
            var u = UnitRx.Match(text[(m.Index + m.Length)..]);
            var unit = u.Success ? u.Groups[1].Value.ToLowerInvariant() : "";
            // canonical units so that "2 kg" matches the fact "2000 g"
            (v, unit) = unit switch
            {
                "eur" => (v, "€"),
                "kg" => (v * 1000, "g"),
                "mg" => (v / 1000, "g"),
                "µg" or "mcg" => (v / 1_000_000, "g"),
                "l" => (v * 1000, "ml"),
                _ => (v, unit),
            };
            list.Add((Math.Round(v, 6), m.Value, unit));
        }
        return list;
    }

    /// <summary>A value is verified if a fact has the same number with the same unit (or the copy/fact gives no unit).</summary>
    private static bool Known(Dictionary<double, HashSet<string>> known, double value, string unit)
    {
        var hit = known.FirstOrDefault(kv => Math.Abs(kv.Key - value) < 1e-9);
        if (hit.Value is null) return false;
        return unit.Length == 0 || hit.Value.Contains(unit) || hit.Value.Contains("");
    }

    public static CheckResult Check(PostSpec spec, ResearchResult research, Brief brief, ReviewConfig cfg)
    {
        var result = new CheckResult();
        var factText = string.Join("\n", research.Facts.Select(f => f.Text));
        var known = new Dictionary<double, HashSet<string>>();
        void AddKnown(double v, string unit)
        {
            if (!known.TryGetValue(v, out var set)) known[v] = set = new HashSet<string>();
            set.Add(unit);
        }
        foreach (var (v, _, unit) in ExtractNumbersWithUnits(factText)) AddKnown(v, unit);
        foreach (var p in research.Products)
        foreach (var o in p.Offers.Where(o => o.Price.HasValue))
            AddKnown((double)o.Price!.Value, "€");

        // dates/numbers from the brief's timing context are allowed (e.g. "1. 12.")
        var briefNumbers = ExtractNumbers($"{brief.PlannedPublishDate.Replace('-', ' ')} {brief.CampaignContext}").Select(n => n.Value).ToHashSet();

        // verify declared calculations
        var calcValues = new HashSet<double>();
        foreach (var calc in spec.Calculations)
        {
            try
            {
                var value = ExpressionEvaluator.Evaluate(calc.Expression);
                var shown = ExtractNumbers(calc.Display).FirstOrDefault();
                var decimals = shown.Raw?.Contains(',') == true ? shown.Raw.Split(',')[1].Length : (shown.Raw?.Contains('.') == true && !Regex.IsMatch(shown.Raw, @"\.\d{3}") ? shown.Raw.Split('.')[1].Length : 0);
                var tolerance = 0.5 * Math.Pow(10, -decimals) + 1e-9;
                if (shown.Raw is null || Math.Abs(Math.Round(value, decimals) - shown.Value) > tolerance)
                    result.Issues.Add(new CheckIssue { Severity = "blocker", Check = "calculation", Message = $"Izračun '{calc.Display}' ne odgovara izrazu {calc.Expression} = {value:0.####}." });
                else calcValues.Add(shown.Value);

                foreach (var (v, raw) in ExtractNumbers(calc.Expression.Replace(".", ",")))
                    if (!known.ContainsKey(v) && !(v <= 10 && v == Math.Floor(v)) && v != 100)
                        result.Issues.Add(new CheckIssue { Severity = "major", Check = "calculation", Message = $"Izračun '{calc.Display}' koristi broj {raw} koji nije u činjenicama." });
            }
            catch (Exception ex)
            {
                result.Issues.Add(new CheckIssue { Severity = "blocker", Check = "calculation", Message = $"Izraz '{calc.Expression}' nije valjan: {ex.Message}" });
            }
        }

        foreach (var (slide, field, text) in Texts(spec))
        {
            foreach (var (value, raw, unit) in ExtractNumbersWithUnits(text))
            {
                if (Known(known, value, unit) || calcValues.Contains(value))
                {
                    result.VerifiedNumbers.Add($"{raw} (slajd {slide}, {field})");
                    continue;
                }
                // list indices / step numbers and dates from the brief carry no unit ("5 %" or "30 %" are claims)
                if (unit.Length == 0 && ((value <= 10 && value == Math.Floor(value)) || briefNumbers.Contains(value)))
                {
                    result.StructuralNumbers.Add($"{raw} (slajd {slide}, {field})");
                    continue;
                }
                result.Issues.Add(new CheckIssue
                {
                    Severity = "blocker",
                    Check = "unverified_number",
                    Slide = slide,
                    Message = $"Broj '{raw}' u polju {field} nije pronađen u provjerenim činjenicama niti je deklariran kao izračun.",
                });
            }

            var lower = text.ToLowerInvariant();
            foreach (var term in cfg.RiskyTerms)
            {
                if (lower.Contains(term) && !factText.Contains(term, StringComparison.OrdinalIgnoreCase))
                    result.Issues.Add(new CheckIssue { Severity = "major", Check = "risky_claim", Slide = slide, Message = $"Rizična tvrdnja '{term}' u polju {field} – nema je u službenim činjenicama." });
            }
        }

        // fact IDs must exist
        var ids = research.Facts.Select(f => f.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in spec.FactIdsUsed.Where(i => !ids.Contains(i)))
            result.Issues.Add(new CheckIssue { Severity = "minor", Check = "fact_id", Message = $"Navedena činjenica {id} ne postoji." });
        return result;
    }

    /// <summary>All user-visible copy of a post with its location (slide 0 = caption/alt text).</summary>
    public static IEnumerable<(int Slide, string Field, string Text)> Texts(PostSpec spec)
    {
        foreach (var s in spec.Slides)
        {
            foreach (var (f, t) in new[]
                     {
                         ("kicker", s.Kicker), ("headline", s.Headline), ("subheadline", s.Subheadline), ("body", s.Body),
                         ("badge", s.Badge), ("stat_value", s.StatValue), ("stat_label", s.StatLabel), ("footnote", s.Footnote), ("cta", s.Cta),
                     })
                if (!string.IsNullOrWhiteSpace(t)) yield return (s.Index, f, TextLayout.StripMarkup(t));
            for (int i = 0; i < s.Bullets.Count; i++) yield return (s.Index, $"bullet{i + 1}", s.Bullets[i]);
            for (int i = 0; i < s.Items.Count; i++)
                yield return (s.Index, $"item{i + 1}", $"{s.Items[i].Label} {s.Items[i].Title} {s.Items[i].Text}");
        }
        yield return (0, "caption", spec.Caption);
        yield return (0, "alt_text", spec.AltText);
    }
}

/// <summary>Tiny recursive-descent evaluator for + - * / and parentheses (for declared calculations).</summary>
public static class ExpressionEvaluator
{
    public static double Evaluate(string expr)
    {
        var s = expr.Replace(" ", "").Replace(",", ".");
        int pos = 0;
        var v = ParseSum(s, ref pos);
        if (pos != s.Length) throw new FormatException($"neočekivan znak na poziciji {pos}");
        return v;
    }

    private static double ParseSum(string s, ref int pos)
    {
        var v = ParseProduct(s, ref pos);
        while (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
        {
            var op = s[pos++];
            var r = ParseProduct(s, ref pos);
            v = op == '+' ? v + r : v - r;
        }
        return v;
    }

    private static double ParseProduct(string s, ref int pos)
    {
        var v = ParseFactor(s, ref pos);
        while (pos < s.Length && (s[pos] == '*' || s[pos] == '/' || s[pos] == '×' || s[pos] == ':'))
        {
            var op = s[pos++];
            var r = ParseFactor(s, ref pos);
            v = op is '*' or '×' ? v * r : r == 0 ? throw new DivideByZeroException() : v / r;
        }
        return v;
    }

    private static double ParseFactor(string s, ref int pos)
    {
        if (pos < s.Length && s[pos] == '-') { pos++; return -ParseFactor(s, ref pos); }
        if (pos < s.Length && s[pos] == '(')
        {
            pos++;
            var v = ParseSum(s, ref pos);
            if (pos >= s.Length || s[pos] != ')') throw new FormatException("nedostaje ')'");
            pos++;
            return v;
        }
        var start = pos;
        while (pos < s.Length && (char.IsDigit(s[pos]) || s[pos] == '.')) pos++;
        if (start == pos) throw new FormatException($"očekivan broj na poziciji {pos}");
        return double.Parse(s[start..pos], CultureInfo.InvariantCulture);
    }
}

/// <summary>Instagram platform rules + render QA (contrast, overflow, safe zones, assets, logo).</summary>
public static class PostRules
{
    private static readonly Regex HashtagRx = new(@"^#[\p{L}\p{N}_]+$", RegexOptions.Compiled);

    public static List<CheckIssue> Instagram(PostSpec spec, InstagramConfig cfg)
    {
        var issues = new List<CheckIssue>();
        var full = spec.Caption + "\n\n" + string.Join(" ", spec.Hashtags);
        if (full.Length > cfg.MaxCaptionChars)
            issues.Add(new CheckIssue { Severity = "blocker", Check = "caption_length", Message = $"Opis ima {full.Length} znakova (max {cfg.MaxCaptionChars})." });
        if (spec.Hashtags.Count > cfg.MaxHashtags)
            issues.Add(new CheckIssue { Severity = "major", Check = "hashtags", Message = $"{spec.Hashtags.Count} hashtagova (max {cfg.MaxHashtags})." });
        foreach (var h in spec.Hashtags.Where(h => !HashtagRx.IsMatch(h)))
            issues.Add(new CheckIssue { Severity = "major", Check = "hashtags", Message = $"Neispravan hashtag '{h}'." });
        if (spec.Caption.Contains('#'))
            issues.Add(new CheckIssue { Severity = "minor", Check = "hashtags", Message = "Hashtagovi trebaju biti u polju hashtags, ne u opisu." });
        var hook = spec.Caption.Split('\n').FirstOrDefault() ?? "";
        if (hook.Length > cfg.HookMaxChars)
            issues.Add(new CheckIssue { Severity = "minor", Check = "hook", Message = $"Prvi red opisa ima {hook.Length} znakova – Instagram prikazuje ~{cfg.HookMaxChars} prije 'više'." });
        if (string.IsNullOrWhiteSpace(spec.AltText))
            issues.Add(new CheckIssue { Severity = "minor", Check = "alt_text", Message = "Nedostaje alt tekst (pristupačnost)." });

        var n = spec.Slides.Count;
        var (min, max) = spec.Format switch
        {
            PostFormat.SingleImage => (1, 1),
            PostFormat.Carousel => (2, cfg.MaxCarouselSlides),
            PostFormat.StorySequence => (1, 10),
            _ => (1, 12),
        };
        if (n < min || n > max)
            issues.Add(new CheckIssue { Severity = "blocker", Check = "slide_count", Message = $"Format {spec.Format} ima {n} slajdova (dopušteno {min}–{max})." });
        if (spec.Format == PostFormat.Reel)
        {
            var total = spec.Slides.Sum(ReelRenderer.SceneDuration);
            if (total is < 5 or > 90)
                issues.Add(new CheckIssue { Severity = "major", Check = "reel_duration", Message = $"Trajanje reela {total:0.0} s (preporuka 5–90 s)." });
        }
        return issues;
    }

    public static List<CheckIssue> Render(IEnumerable<SlideReport> reports)
    {
        var issues = new List<CheckIssue>();
        foreach (var r in reports)
        {
            foreach (var t in r.Texts)
            {
                if (t.Contrast < t.Required)
                    issues.Add(new CheckIssue { Severity = "major", Check = "contrast", Slide = r.Slide, Message = $"Kontrast {t.Contrast:0.0}:1 za '{Short(t.Text)}' ({t.Field}) je ispod {t.Required:0.0}:1." });
                if (t.Truncated)
                    issues.Add(new CheckIssue { Severity = "major", Check = "overflow", Slide = r.Slide, Message = $"Tekst '{Short(t.Text)}' ({t.Field}) ne stane i skraćen je – skratite tekst." });
                else if (t.Overflow)
                    issues.Add(new CheckIssue { Severity = "minor", Check = "overflow", Slide = r.Slide, Message = $"Tekst '{Short(t.Text)}' ({t.Field}) je na minimalnoj veličini – razmislite o kraćem tekstu." });
                if (t.OutsideSafeZone)
                    issues.Add(new CheckIssue { Severity = "major", Check = "safe_zone", Slide = r.Slide, Message = $"'{Short(t.Text)}' ({t.Field}) izlazi iz sigurne zone." });
            }
            foreach (var a in r.MissingAssets)
                issues.Add(new CheckIssue { Severity = "blocker", Check = "asset", Slide = r.Slide, Message = $"Asset {a} ne postoji." });
            if (r.Slide == 1 && !r.LogoDrawn)
                issues.Add(new CheckIssue { Severity = "minor", Check = "logo", Slide = 1, Message = "Logo nije prikazan na prvom slajdu." });
        }
        return issues;
    }

    private static string Short(string s) => s.Length <= 40 ? s : s[..40] + "…";
}
