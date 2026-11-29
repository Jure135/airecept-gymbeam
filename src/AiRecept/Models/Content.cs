using System.ComponentModel;

namespace AiRecept.Models;

// ---------------------------------------------------------------------------------------------
// Models produced by the LLM. The JSON schemas sent to the model (structured outputs) are
// generated from these classes by SchemaGenerator, so code and prompts can never drift apart.
// [Description] texts end up in the schema and guide the model.
// ---------------------------------------------------------------------------------------------

public enum ClaimStatus { Verified, Assumption }

public enum PostGoal { Education, Engagement, ProductShowcase, PurchaseIntent }

public enum PostFormat { SingleImage, Carousel, StorySequence, Reel }

public enum SlideTemplate { Cover, ProductHero, Fact, Stat, Split, Grid, Steps, Cta }

public enum BackgroundStyle { BrandSolid, BrandGradient, Dark, Light, Festive, AiPhoto }

public enum ProductStyle { Cutout, Card, None }

public enum IssueSeverity { Blocker, Major, Minor }

// ------------------------------------ Phase 2: brand analysis ------------------------------------

public sealed class BrandAnalysis
{
    [Description("Executive summary of how the brand presents itself on Instagram (3-5 sentences, Croatian).")]
    public string Summary { get; set; } = "";

    [Description("Analysis sections. Use exactly these keys in this order: positioning, audience, tone_of_voice, themes, visual_style, product_presentation, people_presentation, formats_and_cadence, engagement.")]
    public List<AnalysisSection> Sections { get; set; } = new();

    public VoiceGuide Voice { get; set; } = new();

    [Description("Brand palette for the designs. Prefer colours verified from the website CSS/logo; mark seasonal colours taken from packaging with role 'seasonal'.")]
    public List<PaletteColor> Palette { get; set; } = new();

    [Description("Concrete do's for content creation, derived from the evidence.")]
    public List<string> Dos { get; set; } = new();

    [Description("Concrete don'ts (things that would break brand identity, accuracy or legal safety).")]
    public List<string> Donts { get; set; } = new();

    [Description("Content opportunities / gaps you see for this brand, each backed by evidence.")]
    public List<Opportunity> Opportunities { get; set; } = new();

    [Description("Sources that could not be accessed or only partially, and what that means for the conclusions.")]
    public List<UnavailableSource> UnavailableSources { get; set; } = new();
}

public sealed class AnalysisSection
{
    [Description("Section key, e.g. tone_of_voice.")]
    public string Key { get; set; } = "";
    [Description("Human readable Croatian title.")]
    public string Title { get; set; } = "";
    public List<Claim> Claims { get; set; } = new();
}

public sealed class Claim
{
    [Description("One concrete conclusion (Croatian).")]
    public string Text { get; set; } = "";
    [Description("verified = directly supported by the cited evidence; assumption = inference/estimate that should be checked.")]
    public ClaimStatus Status { get; set; }
    [Description("Evidence IDs from the context: source IDs (S1..), fact IDs (F1..), Instagram observation IDs (IG1..), asset IDs (A1..). Empty only for assumptions.")]
    public List<string> Evidence { get; set; } = new();
}

public sealed class VoiceGuide
{
    [Description("'vi' if the brand addresses followers formally (Vi/Vaše), 'ti' if informally.")]
    public string AddressForm { get; set; } = "vi";
    public List<string> Traits { get; set; } = new();
    [Description("Short example phrases in the brand voice (quote real captions when available).")]
    public List<string> ExamplePhrases { get; set; } = new();
    public string EmojiUsage { get; set; } = "";
    [Description("Brand hashtags observed in real captions, without spaces, including the # sign.")]
    public List<string> BrandHashtags { get; set; } = new();
    [Description("Typical caption structure (hook, body, CTA, hashtags).")]
    public string CaptionStructure { get; set; } = "";
}

public sealed class PaletteColor
{
    [Description("Hex colour like #FF4100.")]
    public string Hex { get; set; } = "";
    [Description("primary | secondary | dark | light | accent | seasonal")]
    public string Role { get; set; } = "";
    [Description("Where it comes from (evidence ID + short note).")]
    public string Evidence { get; set; } = "";
}

public sealed class Opportunity
{
    public string Idea { get; set; } = "";
    public string Rationale { get; set; } = "";
    public List<string> Evidence { get; set; } = new();
}

public sealed class UnavailableSource
{
    public string Source { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Impact { get; set; } = "";
}

// ------------------------------------ Phase 3: content plan ------------------------------------

public sealed class ContentPlan
{
    [Description("How the three posts work together (Croatian, 2-4 sentences).")]
    public string StrategyNote { get; set; } = "";
    public List<PostConcept> Posts { get; set; } = new();
}

public sealed class PostConcept
{
    [Description("1, 2 or 3.")]
    public int Number { get; set; }
    public string WorkingTitle { get; set; } = "";
    public PostGoal Goal { get; set; }
    [Description("Primary success metric, e.g. spremanja (saves), komentari, dijeljenja, klikovi na link u biografiji.")]
    public string PrimaryMetric { get; set; } = "";
    public PostFormat Format { get; set; }
    [Description("The creative concept in 2-4 sentences (Croatian).")]
    public string Concept { get; set; } = "";
    [Description("Why this goal/format/concept fits THIS brand (Croatian), referencing evidence.")]
    public string WhyItFitsBrand { get; set; } = "";
    public List<string> Evidence { get; set; } = new();
    public List<string> ProductIds { get; set; } = new();
    [Description("Fact IDs the post will rely on. Every product claim, number and price must come from these.")]
    public List<string> FactIds { get; set; } = new();
    public List<SlideOutline> Outline { get; set; } = new();
    public string Cta { get; set; } = "";
    [Description("Main risk (accuracy, legal, brand) and how the post avoids it.")]
    public string Risks { get; set; } = "";
}

public sealed class SlideOutline
{
    public int Index { get; set; }
    [Description("hook | value | proof | product | engagement | cta")]
    public string Purpose { get; set; } = "";
    public string Idea { get; set; } = "";
}

// ------------------------------------ Phase 4: production spec ------------------------------------

public sealed class PostSpec
{
    public int PostNumber { get; set; }
    public PostFormat Format { get; set; }
    [Description("Internal title of the post.")]
    public string Title { get; set; } = "";
    [Description("Slides in order. single_image = exactly 1, carousel = 3-10, story_sequence = 2-6, reel = 3-6 scenes.")]
    public List<SlideSpec> Slides { get; set; } = new();
    [Description("Instagram caption WITHOUT hashtags, in the brand voice. First line is the hook (max ~125 characters). Use line breaks and emojis like the brand does.")]
    public string Caption { get; set; } = "";
    [Description("3-5 hashtags including brand hashtags, each starting with #.")]
    public List<string> Hashtags { get; set; } = new();
    [Description("Accessibility alt text describing the visual (Croatian, max 2 sentences).")]
    public string AltText { get; set; } = "";
    [Description("Every number that is NOT literally present in the facts but derived from them (e.g. price per serving) must be declared here.")]
    public List<Calculation> Calculations { get; set; } = new();
    public List<string> FactIdsUsed { get; set; } = new();
    [Description("Short art-direction rationale: layout, colours, hierarchy (Croatian).")]
    public string DesignRationale { get; set; } = "";
}

public sealed class SlideSpec
{
    public int Index { get; set; }
    public SlideTemplate Template { get; set; }
    public BackgroundStyle Background { get; set; }
    [Description("Only for background ai_photo: English prompt for a photographic background WITHOUT text, logos or products. Otherwise empty string.")]
    public string AiBackgroundPrompt { get; set; } = "";
    [Description("Small uppercase label above the headline (e.g. VODIČ, ADVENT). Empty if not used.")]
    public string Kicker { get; set; } = "";
    [Description("Main headline. Wrap 1-3 words in **double asterisks** to highlight them in the accent colour.")]
    public string Headline { get; set; } = "";
    public string Subheadline { get; set; } = "";
    public string Body { get; set; } = "";
    public List<string> Bullets { get; set; } = new();
    [Description("Items for split (2), grid (2-4) and steps (3-5) templates.")]
    public List<SlideItem> Items { get; set; } = new();
    [Description("Short badge/pill text, e.g. '24 iznenađenja'. Empty if not used.")]
    public string Badge { get; set; } = "";
    [Description("For the stat template: the big number with unit, e.g. '22,5 g'.")]
    public string StatValue { get; set; } = "";
    public string StatLabel { get; set; } = "";
    [Description("Asset IDs (A..) of product images to show, chosen from the asset catalogue.")]
    public List<string> AssetIds { get; set; } = new();
    public ProductStyle ProductStyle { get; set; }
    [Description("Small source / legal note, e.g. 'Izvor: gymbeam.hr, 29. 11. 2026.'")]
    public string Footnote { get; set; } = "";
    [Description("Call-to-action pill text, e.g. 'Link u opisu profila'.")]
    public string Cta { get; set; } = "";
    [Description("Reel/story scene duration in seconds (2-5). Use 0 for feed images.")]
    public double DurationSeconds { get; set; }
}

public sealed class SlideItem
{
    [Description("Short label such as A, B, 1, 2 or a word.")]
    public string Label { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    [Description("Optional asset ID for the item image, empty if none.")]
    public string AssetId { get; set; } = "";
}

public sealed class Calculation
{
    [Description("The value exactly as it appears in the copy, e.g. '1,20 €'.")]
    public string Display { get; set; } = "";
    [Description("Arithmetic expression using only numbers from the facts, + - * / and parentheses, e.g. '39.95 / (1000 / 30)'.")]
    public string Expression { get; set; } = "";
    public List<string> FactIds { get; set; } = new();
    public string Explanation { get; set; } = "";
}

// ------------------------------------ Phase 5: review ------------------------------------

public sealed class PostReview
{
    public int PostNumber { get; set; }
    public ReviewScores Scores { get; set; } = new();
    public List<ReviewIssue> Issues { get; set; } = new();
    [Description("true if the post can be delivered as-is (no blocker or major issue left after your revision).")]
    public bool Approved { get; set; }
    [Description("Short Croatian summary of the review.")]
    public string Summary { get; set; } = "";
    [Description("true if revised_spec differs from the input spec.")]
    public bool SpecChanged { get; set; }
    [Description("Complete corrected spec (copy the input spec unchanged if no change is needed).")]
    public PostSpec RevisedSpec { get; set; } = new();
}

public sealed class ReviewScores
{
    [Description("1-10")] public int BrandConsistency { get; set; }
    [Description("1-10")] public int Legibility { get; set; }
    [Description("1-10")] public int ProductAccuracy { get; set; }
    [Description("1-10")] public int CopyQuality { get; set; }
    [Description("1-10")] public int GoalFit { get; set; }
}

public sealed class ReviewIssue
{
    public IssueSeverity Severity { get; set; }
    [Description("Slide index (1-based), 0 for caption/whole post.")]
    public int Slide { get; set; }
    [Description("accuracy | brand | legibility | language | layout | goal | legal | other")]
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Fix { get; set; } = "";
    [Description("true if the fix is already applied in revised_spec.")]
    public bool Fixed { get; set; }
}
