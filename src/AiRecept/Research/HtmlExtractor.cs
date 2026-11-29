using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AiRecept.Models;
using AngleSharp.Html.Parser;

namespace AiRecept.Research;

public sealed class PageInfo
{
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string MetaDescription { get; set; } = "";
    public string ThemeColor { get; set; } = "";
    public Dictionary<string, string> OpenGraph { get; set; } = new();
    public List<JsonNode> JsonLd { get; set; } = new();
    public List<string> Stylesheets { get; set; } = new();
    public List<(string Href, int Size)> Icons { get; set; } = new();
    public string VisibleText { get; set; } = "";
    public List<string> InlineStyles { get; set; } = new();
}

/// <summary>Extracts structured, verifiable data from HTML: meta tags, OpenGraph, JSON-LD, CSS links, text.</summary>
public static class HtmlExtractor
{
    public static PageInfo Parse(string html, string url)
    {
        var doc = new HtmlParser().ParseDocument(html);
        var info = new PageInfo { Url = url, Title = (doc.Title ?? "").Trim() };

        foreach (var m in doc.QuerySelectorAll("meta"))
        {
            var name = (m.GetAttribute("name") ?? m.GetAttribute("property") ?? "").Trim().ToLowerInvariant();
            var content = (m.GetAttribute("content") ?? "").Trim();
            if (name == "description") info.MetaDescription = content;
            else if (name == "theme-color") info.ThemeColor = content;
            else if (name.StartsWith("og:")) info.OpenGraph[name] = content;
        }

        foreach (var s in doc.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                var node = JsonNode.Parse(s.TextContent);
                if (node is not null) info.JsonLd.Add(node);
            }
            catch (Exception) { /* broken JSON-LD is ignored */ }
        }

        foreach (var l in doc.QuerySelectorAll("link"))
        {
            var rel = (l.GetAttribute("rel") ?? "").ToLowerInvariant();
            var href = l.GetAttribute("href");
            if (string.IsNullOrWhiteSpace(href)) continue;
            var abs = Absolutize(url, href);
            if (rel.Contains("stylesheet")) info.Stylesheets.Add(abs);
            if (rel.Contains("icon"))
            {
                var sizes = l.GetAttribute("sizes") ?? "";
                var m = Regex.Match(sizes, @"(\d+)x\d+");
                info.Icons.Add((abs, m.Success ? int.Parse(m.Groups[1].Value) : rel.Contains("apple") ? 180 : 32));
            }
        }

        foreach (var st in doc.QuerySelectorAll("style")) info.InlineStyles.Add(st.TextContent);

        foreach (var junk in doc.QuerySelectorAll("script, style, noscript, svg, template").ToList()) junk.Remove();
        var text = doc.Body?.TextContent ?? "";
        info.VisibleText = Regex.Replace(text, @"\s+", " ").Trim();
        return info;
    }

    public static string Absolutize(string baseUrl, string href)
    {
        if (Uri.TryCreate(href, UriKind.Absolute, out var abs)) return abs.ToString();
        return Uri.TryCreate(new Uri(baseUrl), href, out var rel) ? rel.ToString() : href;
    }

    public static string StripHtml(string s) =>
        WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(s ?? "", "<[^>]+>", " "), @"\s+", " ")).Trim();
}

/// <summary>Schema.org JSON-LD helpers (Organization, Product, Offer, FAQPage, AggregateRating).</summary>
public static class JsonLd
{
    /// <summary>Flattens JSON-LD documents (arrays, @graph, mainEntity) into a list of typed nodes.</summary>
    public static List<JsonObject> Flatten(IEnumerable<JsonNode> docs)
    {
        var result = new List<JsonObject>();
        void Visit(JsonNode? n, int depth)
        {
            if (n is null || depth > 6) return;
            if (n is JsonArray arr) { foreach (var x in arr) Visit(x, depth + 1); return; }
            if (n is not JsonObject o) return;
            if (o.ContainsKey("@type")) result.Add(o);
            if (o["@graph"] is JsonNode g) Visit(g, depth + 1);
            if (o["mainEntity"] is JsonNode me) Visit(me, depth + 1);
        }
        foreach (var d in docs) Visit(d, 0);
        return result;
    }

    public static bool IsType(JsonObject o, string type)
    {
        var t = o["@type"];
        if (t is JsonValue v) return string.Equals(v.ToString(), type, StringComparison.OrdinalIgnoreCase);
        if (t is JsonArray a) return a.Any(x => string.Equals(x?.ToString(), type, StringComparison.OrdinalIgnoreCase));
        return false;
    }

    public static string Str(JsonNode? n)
    {
        if (n is null) return "";
        if (n is JsonValue v) return HtmlExtractor.StripHtml(v.ToString());
        if (n is JsonObject o) return Str(o["name"] ?? o["url"] ?? o["@id"]);
        if (n is JsonArray a && a.Count > 0) return Str(a[0]);
        return "";
    }

    public static List<string> Strings(JsonNode? n)
    {
        var list = new List<string>();
        if (n is JsonArray a) list.AddRange(a.Select(Str).Where(s => s.Length > 0));
        else if (Str(n) is { Length: > 0 } s) list.Add(s);
        return list;
    }

    public static Product? ToProduct(JsonObject o, string url)
    {
        if (!IsType(o, "Product") && !IsType(o, "ProductGroup")) return null;
        var p = new Product
        {
            Name = Str(o["name"]).Trim(),
            Url = url,
            Brand = Str(o["brand"]),
            Sku = Str(o["sku"]),
            Category = Str(o["category"]),
            Description = Str(o["description"]),
        };

        void AddOffer(JsonObject off)
        {
            decimal? price = null;
            var ps = off["price"]?.ToString();
            if (decimal.TryParse(ps, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d)) price = d;
            p.Offers.Add(new Offer
            {
                Name = Str(off["name"]),
                Price = price,
                Currency = Str(off["priceCurrency"]),
                Availability = Str(off["availability"]).Replace("https://schema.org/", "").Replace("http://schema.org/", ""),
                Gtin = Str(off["gtin13"] ?? off["gtin"]),
                Url = Str(off["url"]),
            });
        }

        switch (o["offers"])
        {
            case JsonObject agg when agg["offers"] is JsonArray inner:
                foreach (var x in inner.OfType<JsonObject>()) AddOffer(x);
                break;
            case JsonObject single:
                AddOffer(single);
                break;
            case JsonArray many:
                foreach (var x in many.OfType<JsonObject>()) AddOffer(x);
                break;
        }

        if (o["aggregateRating"] is JsonObject r)
        {
            if (double.TryParse(r["ratingValue"]?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var rv)) p.RatingValue = rv;
            if (int.TryParse((r["reviewCount"] ?? r["ratingCount"])?.ToString(), out var rc)) p.RatingCount = rc;
        }
        return p;
    }

    public static List<string> ProductImages(JsonObject o) => Strings(o["image"]);

    public static List<FaqItem> Faq(IEnumerable<JsonObject> nodes)
    {
        var list = new List<FaqItem>();
        foreach (var n in nodes.Where(n => IsType(n, "Question")))
        {
            var q = Str(n["name"]);
            var a = n["acceptedAnswer"] is JsonObject ans ? Str(ans["text"]) : "";
            if (q.Length > 0 && a.Length > 0) list.Add(new FaqItem { Question = q, Answer = a });
        }
        return list;
    }
}

/// <summary>Finds brand colours and fonts in CSS (verifiable evidence for the brand kit).</summary>
public static class CssAnalyzer
{
    private static readonly HashSet<string> Generic = new(StringComparer.OrdinalIgnoreCase)
    {
        "inherit", "initial", "unset", "sans-serif", "serif", "monospace", "system-ui", "ui-sans-serif",
        "ui-monospace", "cursive", "fantasy", "-apple-system", "blinkmacsystemfont", "helvetica", "arial",
        "helvetica neue", "segoe ui", "roboto", "apple color emoji", "segoe ui emoji",
    };

    public static List<(string Family, int Count)> FontFamilies(string css)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(css, @"font-family\s*:\s*([^;}]+)"))
        {
            var first = m.Groups[1].Value.Split(',')[0].Trim().Trim('"', '\'');
            if (first.Length == 0 || first.StartsWith("var(") || Generic.Contains(first)) continue;
            counts[first] = counts.GetValueOrDefault(first) + 1;
        }
        foreach (Match m in Regex.Matches(css, @"@font-face\s*\{[^}]*?font-family\s*:\s*([^;}]+)"))
        {
            var fam = m.Groups[1].Value.Trim().Trim('"', '\'');
            if (fam.Length > 0 && !Generic.Contains(fam)) counts[fam] = counts.GetValueOrDefault(fam) + 3;
        }
        return counts.OrderByDescending(kv => kv.Value).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    public static List<(string Hex, int Count)> HexColors(string css)
    {
        var counts = new Dictionary<string, int>();
        foreach (Match m in Regex.Matches(css, @"#([0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b"))
        {
            var h = m.Groups[1].Value.ToLowerInvariant();
            if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
            if (h.Length == 8)
            {
                if (!h.EndsWith("ff")) continue; // semi-transparent overlays are not brand colours
                h = h[..6];
            }
            counts["#" + h] = counts.GetValueOrDefault("#" + h) + 1;
        }
        return counts.OrderByDescending(kv => kv.Value).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    public static Dictionary<string, string> ColorVariables(string css)
    {
        var dict = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(css, @"(--[\w-]+)\s*:\s*(#[0-9a-fA-F]{3,8})\b"))
            dict.TryAdd(m.Groups[1].Value, m.Groups[2].Value.ToLowerInvariant());
        return dict;
    }

    public static (double H, double S, double V) Hsv(string hex)
    {
        var c = SkiaSharp.SKColor.Parse(hex);
        c.ToHsv(out var h, out var s, out var v);
        return (h, s / 100.0, v / 100.0);
    }
}
