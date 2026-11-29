namespace AiRecept.Models;

/// <summary>
/// Phase 0 output: everything the human tells the recipe up-front (interactive briefing or brief.json).
/// </summary>
public sealed class Brief
{
    public string BrandName { get; set; } = "";
    /// <summary>Instagram handle without '@'.</summary>
    public string InstagramHandle { get; set; } = "";
    public string WebsiteUrl { get; set; } = "";
    /// <summary>Why this brand was chosen (the assignment asks for a short explanation).</summary>
    public string WhyThisBrand { get; set; } = "";
    /// <summary>Product pages to promote (official webshop URLs).</summary>
    public List<string> ProductUrls { get; set; } = new();
    /// <summary>Extra official pages (about us, catalogue, campaign landing pages).</summary>
    public List<string> ExtraUrls { get; set; } = new();
    public string Audience { get; set; } = "";
    public List<string> Goals { get; set; } = new();
    public List<string> PreferredFormats { get; set; } = new();
    /// <summary>Role models, inspiration accounts, links, moodboard notes.</summary>
    public string Inspiration { get; set; } = "";
    /// <summary>Hard rules from the client (e.g. "persiranje", "bez cijena u vizualu").</summary>
    public string Constraints { get; set; } = "";
    /// <summary>Timing / seasonality / campaign context (e.g. "objava 30. 11. 2026, Advent počinje 1. 12.").</summary>
    public string CampaignContext { get; set; } = "";
    /// <summary>Planned publish date (ISO yyyy-MM-dd). Used for seasonal relevance and allowed dates in copy.</summary>
    public string PlannedPublishDate { get; set; } = "";
    public string Language { get; set; } = "hr";
    public int PostCount { get; set; } = 3;
    /// <summary>Local reference files: logo, product photos, Instagram screenshots, observation notes.</summary>
    public List<BriefInput> Inputs { get; set; } = new();
}

public sealed class BriefInput
{
    /// <summary>logo | product_photo | instagram_screenshot | instagram_observations | reference | note</summary>
    public string Kind { get; set; } = "reference";
    /// <summary>Path relative to the brief file (copied into the run folder during the brief phase).</summary>
    public string Path { get; set; } = "";
    public string Description { get; set; } = "";
}
