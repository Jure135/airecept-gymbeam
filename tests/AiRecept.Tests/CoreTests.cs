using System.Text.Json.Nodes;
using AiRecept.Core;
using AiRecept.Llm;
using AiRecept.Models;
using AiRecept.Rendering;
using AiRecept.Research;
using SkiaSharp;

namespace AiRecept.Tests;

public class SchemaTests
{
    [Fact]
    public void Schema_is_strict_and_uses_snake_case()
    {
        var schema = SchemaGenerator.For<PostSpec>();
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        var props = schema["properties"]!.AsObject();
        Assert.True(props.ContainsKey("fact_ids_used"));
        Assert.True(props.ContainsKey("design_rationale"));
        var format = props["format"]!.AsObject();
        Assert.Contains("single_image", format["enum"]!.AsArray().Select(e => e!.GetValue<string>()));
    }

    [Fact]
    public void Validator_reports_missing_unknown_and_enum_errors()
    {
        var schema = SchemaGenerator.For<SlideOutline>();
        var bad = JsonNode.Parse("""{"index": "x", "purpose": "hook", "extra": 1}""");
        var errors = SchemaGenerator.Validate(bad, schema);
        Assert.Contains(errors, e => e.Contains("idea") && e.Contains("missing"));
        Assert.Contains(errors, e => e.Contains("extra") && e.Contains("unexpected"));
        Assert.Contains(errors, e => e.Contains("index") && e.Contains("integer"));
    }

    [Fact]
    public void Model_round_trips_through_json()
    {
        var spec = new PostSpec { PostNumber = 2, Format = PostFormat.Reel, Slides = { new SlideSpec { Template = SlideTemplate.ProductHero, Background = BackgroundStyle.Festive } } };
        var json = Json.Serialize(spec);
        Assert.Contains("\"product_hero\"", json);
        var back = Json.Deserialize<PostSpec>(json);
        Assert.Equal(PostFormat.Reel, back.Format);
        Assert.Equal(BackgroundStyle.Festive, back.Slides[0].Background);
        Assert.Empty(SchemaGenerator.Validate(Json.ParseNode(json), SchemaGenerator.For<PostSpec>()));
    }

    [Fact]
    public void Readable_json_restores_emoji()
    {
        var json = Json.Serialize(new { caption = "Hook 🎄" });
        Assert.Contains("\\uD83C", json, StringComparison.OrdinalIgnoreCase); // System.Text.Json escapes non-BMP
        Assert.Contains("🎄", Json.Readable(json));
    }
}

public class GatewayHashTests
{
    private static LlmRequest Req(string task) => new()
    {
        Name = "t", Phase = "p", System = "sys\nline", Context = "ctx", Task = task, Schema = new JsonObject { ["type"] = "object" },
    };

    [Fact]
    public void Request_hash_ignores_line_ending_style()
    {
        var lf = LlmGateway.RequestHash(LlmGateway.NormalizeNewlines(Req("a\nb\nc")));
        var crlf = LlmGateway.RequestHash(LlmGateway.NormalizeNewlines(Req("a\r\nb\r\nc")));
        Assert.Equal(lf, crlf);
    }

    [Fact]
    public void Request_hash_changes_with_content()
    {
        Assert.NotEqual(LlmGateway.RequestHash(Req("a")), LlmGateway.RequestHash(Req("b")));
    }

    [Fact]
    public void Json_is_extracted_from_fenced_model_output()
    {
        var text = "Evo odgovora:\n```json\n{\"a\": 1}\n```\nHvala";
        Assert.Equal("{\"a\": 1}", Json.ExtractJsonObject(text));
    }
}

public class TextLayoutTests
{
    [Fact]
    public void Highlight_markup_and_glued_punctuation()
    {
        var tokens = TextLayout.Tokens("Koji okus **birate**?").ToList();
        Assert.Equal(new[] { "Koji", "okus", "birate", "?" }, tokens.Select(t => t.Word));
        Assert.True(tokens[2].Highlight);
        Assert.True(tokens[3].Glue);   // "?" sticks to "birate"
        Assert.False(tokens[2].Glue);  // space before ** → not glued
    }

    [Fact]
    public void Units_stay_lowercase_in_uppercase_headlines()
    {
        Assert.Equal("22,5 g PROTEINA U 30 g", TextLayout.UpperSmart("22,5 g proteina u 30 g"));
        Assert.Equal("ŠTO JE U MJERICI?", TextLayout.UpperSmart("Što je u mjerici?"));
    }

    [Fact]
    public void Number_and_unit_never_split()
    {
        Assert.Equal("pakiranje 2 kg za 73,95 €", TextLayout.KeepUnitsTogether("pakiranje 2 kg za 73,95 €"));
    }

    [Fact]
    public void Fit_wraps_text_inside_the_box()
    {
        using var fonts = new FontSet(new Dictionary<string, string>(), "");
        var style = new TextStyle { Weight = 800, MaxSize = 120, MinSize = 20 };
        var box = new SKRect(0, 0, 400, 300);
        var l = TextLayout.Fit("Što je zapravo u **jednoj mjerici**?", box, style, fonts);
        Assert.False(l.Overflow);
        Assert.True(l.Height <= box.Height);
        Assert.All(l.Lines, line => Assert.True(line.Width <= box.Width + 0.5f));
    }
}

public class ImageOpsTests
{
    [Fact]
    public void Cutout_removes_white_background_but_keeps_light_label()
    {
        // white canvas, dark "jar" with a light-grey label touching its right edge (the real-world leak case)
        using var bmp = new SKBitmap(new SKImageInfo(120, 120, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (int y = 0; y < 120; y++)
        for (int x = 0; x < 120; x++)
        {
            var c = SKColors.White;
            if (x is >= 30 and < 90 && y is >= 20 and < 100) c = new SKColor(120, 90, 70);       // jar
            if (x is >= 30 and < 90 && y is >= 45 and < 75) c = new SKColor(238, 238, 236);      // label (light grey)
            bmp.SetPixel(x, y, c);
        }
        Assert.True(ImageOps.HasWhiteBackground(bmp));
        using var cut = ImageOps.CutOutWhiteBackground(bmp);
        Assert.True(cut.Width <= 70 && cut.Height <= 90);           // trimmed to the object
        var labelPixel = cut.GetPixel(cut.Width / 2, cut.Height / 2);
        Assert.True(labelPixel.Alpha > 240, "label must stay opaque");
        Assert.Equal(0, cut.GetPixel(0, 0).Alpha == 255 && cut.GetPixel(0, 0).Red == 255 ? 1 : 0);
    }

    [Fact]
    public void Contrast_ratio_matches_wcag()
    {
        Assert.Equal(21.0, ImageOps.ContrastRatio(SKColors.Black, SKColors.White), 1);
        Assert.InRange(ImageOps.ContrastRatio(SKColors.White, SKColor.Parse("#FF4100")), 3.4, 3.6);
    }
}

public class ResearchParsingTests
{
    private const string Html = """
        <html><head><title>Test shop</title>
        <meta name="description" content="Opis trgovine">
        <meta name="theme-color" content="#ff8c32">
        <link rel="stylesheet" href="/a.css">
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"ItemPage","@graph":[
          {"@type":"Product","name":"Just Whey","description":"Protein. Laboratorijski ispitan.","image":["https://x.hr/media/catalog/product/cache/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/a/b/promo.jpg"],
           "brand":{"@type":"Brand","name":"GymBeam"},"sku":"1",
           "offers":{"@type":"AggregateOffer","offers":[{"@type":"Offer","name":"Just Whey 1000 g - bez okusa","price":39.95,"priceCurrency":"EUR","availability":"https://schema.org/InStock"}]}}]}</script>
        <script type="application/ld+json">{"@type":"FAQPage","mainEntity":[{"@type":"Question","name":"Koliko?","acceptedAnswer":{"@type":"Answer","text":"<p>22,5 g</p>"}}]}</script>
        </head><body><img src="/media/catalog/product/cache/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/j/u/just_whey_vanilla_1_kg.png">
        <img src="/media/catalog/product/cache/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/j/u/just_whey_vanilla_1_kg.png">
        <img src="/media/catalog/product/cache/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/o/t/other_product.png"><p>Tekst</p></body></html>
        """;

    [Fact]
    public void Extracts_meta_jsonld_product_offers_and_faq()
    {
        var info = HtmlExtractor.Parse(Html, "https://x.hr/just-whey.html");
        Assert.Equal("Test shop", info.Title);
        Assert.Equal("#ff8c32", info.ThemeColor);
        var nodes = JsonLd.Flatten(info.JsonLd);
        var product = JsonLd.ToProduct(nodes.First(n => JsonLd.IsType(n, "Product")), "u");
        Assert.NotNull(product);
        Assert.Equal("GymBeam", product!.Brand);
        Assert.Equal(39.95m, product.Offers.Single().Price);
        Assert.Equal("InStock", product.Offers.Single().Availability);
        var faq = JsonLd.Faq(nodes);
        Assert.Equal("22,5 g", faq.Single().Answer);
    }

    [Fact]
    public void Gallery_images_are_ranked_and_resized_and_related_products_filtered()
    {
        var gallery = AiRecept.Phases.ResearchPhase.GalleryImages(Html, "https://x.hr/just-whey.html",
            "https://x.hr/media/catalog/product/cache/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/a/b/promo.jpg");
        Assert.StartsWith("https://x.hr/media/catalog/product/cache/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/j/u/just_whey_vanilla_1_kg.png", gallery[0].Url);
        var tokens = AiRecept.Phases.ResearchPhase.ProductTokens("https://x.hr/just-whey.html", Array.Empty<string>());
        Assert.Contains("whey", tokens);
        Assert.DoesNotContain(gallery.Where(g => tokens.Any(t => g.Url.Contains(t))), g => g.Url.Contains("other_product"));
    }

    [Fact]
    public void Css_analyzer_finds_brand_colour_and_font()
    {
        var css = "body{font-family:Inter,Arial}a{color:#ff4100}.b{background:#FF4100}.c{color:#fff}:root{--color-secondary:#ff4100}";
        Assert.Equal("Inter", CssAnalyzer.FontFamilies(css)[0].Family);
        Assert.Equal("#ff4100", CssAnalyzer.HexColors(css)[0].Hex);
        Assert.Equal("#ff4100", CssAnalyzer.ColorVariables(css)["--color-secondary"]);
    }

    [Fact]
    public void Offer_names_are_shortened_to_the_variant()
    {
        Assert.Equal("500 g - cookies & cream", AiRecept.Phases.ResearchPhase.ShortVariant("Just Whey protein – GymBeam 500 g - cookies & cream", "Just Whey"));
        Assert.Equal("7 x 40 g - paprika", AiRecept.Phases.ResearchPhase.ShortVariant("Proteinski chips - GymBeam 7 x 40 g - paprika", "x"));
    }
}
