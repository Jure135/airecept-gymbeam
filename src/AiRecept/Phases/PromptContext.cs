using System.Text;
using AiRecept.Core;
using AiRecept.Models;

namespace AiRecept.Phases;

/// <summary>
/// Builds the textual context blocks sent to the model. The blocks are deterministic (stable ordering, no
/// timestamps) so identical inputs produce byte-identical prompts → prompt-cache hits and reproducible hashes.
/// </summary>
public static class PromptContext
{
    public static string Brief(Brief b)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<brief>");
        sb.AppendLine($"Brand: {b.BrandName}");
        sb.AppendLine($"Instagram: @{b.InstagramHandle} (https://www.instagram.com/{b.InstagramHandle}/)");
        sb.AppendLine($"Website: {b.WebsiteUrl}");
        sb.AppendLine($"Why this brand: {b.WhyThisBrand}");
        sb.AppendLine($"Products to promote: {string.Join(" | ", b.ProductUrls)}");
        sb.AppendLine($"Audience: {b.Audience}");
        sb.AppendLine($"Goals: {string.Join(" | ", b.Goals)}");
        sb.AppendLine($"Preferred formats: {(b.PreferredFormats.Count > 0 ? string.Join(", ", b.PreferredFormats) : "free choice")}");
        sb.AppendLine($"Inspiration / role models: {b.Inspiration}");
        sb.AppendLine($"Constraints: {b.Constraints}");
        sb.AppendLine($"Campaign context / timing: {b.CampaignContext}");
        sb.AppendLine($"Planned publish date: {b.PlannedPublishDate}");
        sb.AppendLine($"Language of all copy: {b.Language}");
        sb.AppendLine($"Number of posts: {b.PostCount}");
        sb.AppendLine("</brief>");
        return sb.ToString();
    }

    public static string Sources(ResearchResult r)
    {
        var sb = new StringBuilder("<sources>\n");
        foreach (var s in r.Sources)
            sb.AppendLine($"{s.Id} | {s.Kind} | {s.Status.ToString().ToLowerInvariant()} | {s.Url}{(s.Notes.Length > 0 ? " | " + s.Notes : "")}");
        sb.AppendLine("</sources>");
        return sb.ToString();
    }

    public static string Facts(ResearchResult r)
    {
        var sb = new StringBuilder("<facts>\n");
        sb.AppendLine("(verified = read by code from the official source; observed = recorded by a human on Instagram)");
        foreach (var f in r.Facts)
            sb.AppendLine($"{f.Id} [{f.Kind}, {f.Verification}, {f.SourceId}{(f.ProductId.Length > 0 ? ", " + f.ProductId : "")}] {f.Text}");
        sb.AppendLine("</facts>");
        return sb.ToString();
    }

    public static string Products(ResearchResult r)
    {
        var sb = new StringBuilder("<products>\n");
        foreach (var p in r.Products)
        {
            sb.AppendLine($"{p.Id}: {p.Name} | {p.Url} | brand: {p.Brand} | assets: {string.Join(", ", p.AssetIds)}");
        }
        sb.AppendLine("</products>");
        return sb.ToString();
    }

    public static string Assets(ResearchResult r)
    {
        var sb = new StringBuilder("<assets>\n");
        sb.AppendLine("(official images downloaded from the product pages; see the attached contact sheet for what each ID shows)");
        foreach (var a in r.Assets)
        {
            sb.AppendLine($"{a.Id} | {a.Kind} | {(a.ProductId.Length > 0 ? a.ProductId : "-")} | {a.Width}×{a.Height} | " +
                          $"{(a.WhiteBackground ? "white background (cut-out possible)" : "coloured background / scene")} | colours {string.Join(" ", a.DominantColors.Take(4))} | {a.Description}");
        }
        sb.AppendLine("</assets>");
        return sb.ToString();
    }

    public static string BrandKit(ResearchResult r)
    {
        var k = r.BrandKit;
        var sb = new StringBuilder("<brand_kit>\n");
        sb.AppendLine($"primary {k.Primary} | secondary {k.Secondary} | dark {k.Dark} | light {k.Light} | text on primary {k.OnPrimary}");
        sb.AppendLine($"font: {k.FontFamily} ({(k.FontFiles.Count > 0 ? "downloaded, used in the designs" : "not downloadable, system fallback")})");
        foreach (var e in k.ColorEvidence) sb.AppendLine($"evidence: {e}");
        var markSource = k.MarkPng.Contains("glyph") ? "first glyph of the official SVG logo" : k.MarkPng.Length > 0 ? "from favicon/app icon" : "none";
        sb.AppendLine($"logo: {(k.LogoSvg.Length > 0 ? "official SVG" : k.LogoDarkPng.Length > 0 ? "PNG" : "missing")} (dark and white variants); watermark mark: {markSource}");
        sb.AppendLine("</brand_kit>");
        return sb.ToString();
    }

    public static string Analysis(BrandAnalysis a) => "<brand_analysis>\n" + Json.Serialize(a) + "\n</brand_analysis>\n";

    public static string Plan(ContentPlan p) => "<content_plan>\n" + Json.Serialize(p) + "\n</content_plan>\n";

    /// <summary>Full research context (brief + sources + facts + products + assets + brand kit).</summary>
    public static string Research(Brief b, ResearchResult r) =>
        string.Join("\n", Brief(b), Sources(r), Facts(r), Products(r), Assets(r), BrandKit(r));
}
