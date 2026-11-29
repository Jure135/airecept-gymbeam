namespace AiRecept.Models;

/// <summary>Phase 1 output: collected sources, verified facts, products, downloaded assets and the brand kit.</summary>
public sealed class ResearchResult
{
    public DateTimeOffset RetrievedAt { get; set; }
    public List<Source> Sources { get; set; } = new();
    public List<Fact> Facts { get; set; } = new();
    public List<Product> Products { get; set; } = new();
    public List<Asset> Assets { get; set; } = new();
    public BrandKitInfo BrandKit { get; set; } = new();
    public InstagramProfileInfo Instagram { get; set; } = new();
    public List<string> Notes { get; set; } = new();
}

public enum SourceStatus { Ok, Partial, Failed, Unavailable }

public sealed class Source
{
    public string Id { get; set; } = "";
    /// <summary>website | product_page | stylesheet | instagram | manual_observation | font | logo</summary>
    public string Kind { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public SourceStatus Status { get; set; }
    public DateTimeOffset RetrievedAt { get; set; }
    public string Notes { get; set; } = "";
    /// <summary>Local copy of the extracted text (relative to the run directory), for audit.</summary>
    public string LocalText { get; set; } = "";
}

public sealed class Fact
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>product | price | faq | nutrition | organization | social | instagram_observation | brand_style | rating</summary>
    public string Kind { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string ProductId { get; set; } = "";
    /// <summary>verified = read from an official source by the code; observed = recorded by a human from Instagram.</summary>
    public string Verification { get; set; } = "verified";
}

public sealed class Product
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public List<Offer> Offers { get; set; } = new();
    public List<FaqItem> Faq { get; set; } = new();
    public double? RatingValue { get; set; }
    public int? RatingCount { get; set; }
    public List<string> AssetIds { get; set; } = new();
    public string SourceId { get; set; } = "";
}

public sealed class Offer
{
    public string Name { get; set; } = "";
    public decimal? Price { get; set; }
    public string Currency { get; set; } = "";
    public string Availability { get; set; } = "";
    public string Gtin { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class FaqItem
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
}

public sealed class Asset
{
    public string Id { get; set; } = "";
    /// <summary>product_image | logo | mark | favicon | instagram_reference | reference</summary>
    public string Kind { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    /// <summary>Path relative to the run directory.</summary>
    public string LocalPath { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>True when the borders are (near) white, i.e. a packshot that can be cut out safely.</summary>
    public bool WhiteBackground { get; set; }
    public List<string> DominantColors { get; set; } = new();
    public string Description { get; set; } = "";
}

public sealed class BrandKitInfo
{
    public string BrandName { get; set; } = "";
    public string Primary { get; set; } = "#FF4100";
    public string Secondary { get; set; } = "#FF8C32";
    public string Dark { get; set; } = "#1A1A1A";
    public string Light { get; set; } = "#F2F2F2";
    public string OnPrimary { get; set; } = "#FFFFFF";
    public List<string> ExtraColors { get; set; } = new();
    public List<string> ColorEvidence { get; set; } = new();
    public string FontFamily { get; set; } = "";
    public string FontEvidence { get; set; } = "";
    /// <summary>Font files (relative to run dir) keyed by weight, e.g. "800" -> brand/fonts/Inter-800.ttf</summary>
    public Dictionary<string, string> FontFiles { get; set; } = new();
    public string LogoSvg { get; set; } = "";
    public string LogoDarkPng { get; set; } = "";
    public string LogoLightPng { get; set; } = "";
    public string MarkPng { get; set; } = "";
    public string FaviconPng { get; set; } = "";
}

public sealed class InstagramProfileInfo
{
    public string Handle { get; set; } = "";
    public string Url { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string Status { get; set; } = "";
    public string MetaDescription { get; set; } = "";
    public string Notes { get; set; } = "";
}
