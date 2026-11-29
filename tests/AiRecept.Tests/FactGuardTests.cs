using AiRecept.Config;
using AiRecept.Models;
using AiRecept.Review;

namespace AiRecept.Tests;

public class FactGuardTests
{
    private static ResearchResult Research() => new()
    {
        Facts =
        {
            new Fact { Id = "F1", Text = "P1 FAQ – Svaka mjerica od 30 g pruža 22,5 g proteina. Maksimalna dnevna doza je 90 g." },
            new Fact { Id = "F2", Text = "P1 cijena na webu 29. 11. 2026.: 73,95 EUR – varijante: 2000 g - bez okusa (InStock)" },
            new Fact { Id = "F3", Text = "P1 prosječna ocjena: 4.7/5 (8565 ocjena)" },
        },
    };

    private static PostSpec Spec(string headline, string caption = "Opis", params Calculation[] calcs) => new()
    {
        PostNumber = 1,
        Format = PostFormat.SingleImage,
        Slides = { new SlideSpec { Index = 1, Template = SlideTemplate.Stat, Headline = headline } },
        Caption = caption,
        AltText = "alt",
        Calculations = calcs.ToList(),
    };

    private static readonly Brief Brief = new() { PlannedPublishDate = "2026-11-30", CampaignContext = "Prvi prozorčić 1. 12." };

    [Theory]
    [InlineData("22,5 g proteina u **mjerici** od 30 g")]
    [InlineData("Ocjena 4,7/5 iz 8565 ocjena")]
    [InlineData("Samo 73,95 € za 2000 g")]
    [InlineData("Savršen shake u 3 koraka")] // structural small integer
    [InlineData("Od 1. 12.")] // date from the brief
    public void Verified_or_structural_numbers_pass(string headline)
    {
        var r = FactGuard.Check(Spec(headline), Research(), Brief, new ReviewConfig());
        Assert.DoesNotContain(r.Issues, i => i.Check == "unverified_number");
    }

    [Theory]
    [InlineData("25 g proteina po mjerici")]          // invented value
    [InlineData("Sada samo 59,95 €")]                // invented price
    [InlineData("Popust -30 % ovaj tjedan")]         // invented discount
    public void Invented_numbers_are_blocked(string headline)
    {
        var r = FactGuard.Check(Spec(headline), Research(), Brief, new ReviewConfig());
        Assert.Contains(r.Issues, i => i.Check == "unverified_number" && i.Severity == "blocker");
    }

    [Fact]
    public void Declared_calculation_with_correct_arithmetic_is_accepted()
    {
        var calc = new Calculation { Display = "1,11 €", Expression = "73.95 / (2000 / 30)", FactIds = { "F1", "F2" } };
        var r = FactGuard.Check(Spec("Samo 1,11 € po mjerici", "Izračun 1,11 €", calc), Research(), Brief, new ReviewConfig());
        Assert.True(r.Passed, string.Join("; ", r.Issues.Select(i => i.Message)));
    }

    [Fact]
    public void Wrong_calculation_is_blocked()
    {
        var calc = new Calculation { Display = "0,99 €", Expression = "73.95 / (2000 / 30)" };
        var r = FactGuard.Check(Spec("Samo 0,99 € po mjerici", "x", calc), Research(), Brief, new ReviewConfig());
        Assert.Contains(r.Issues, i => i.Check == "calculation" && i.Severity == "blocker");
    }

    [Fact]
    public void Calculation_using_unknown_numbers_is_flagged()
    {
        var calc = new Calculation { Display = "2,50 €", Expression = "125 / 50" };
        var r = FactGuard.Check(Spec("2,50 €", "x", calc), Research(), Brief, new ReviewConfig());
        Assert.Contains(r.Issues, i => i.Check == "calculation" && i.Message.Contains("125"));
    }

    [Fact]
    public void Risky_health_claim_is_flagged()
    {
        var r = FactGuard.Check(Spec("Protein koji pomaže kod mršavljenje"), Research(), Brief, new ReviewConfig());
        Assert.Contains(r.Issues, i => i.Check == "risky_claim");
    }

    [Theory]
    [InlineData("22,5 g", 22.5)]
    [InlineData("10.000 proizvoda", 10000)]
    [InlineData("73,95 €", 73.95)]
    [InlineData("4.7/5", 4.7)]
    public void Numbers_are_parsed_in_croatian_and_english_notation(string text, double expected)
    {
        Assert.Contains(FactGuard.ExtractNumbers(text), n => Math.Abs(n.Value - expected) < 1e-9);
    }

    [Theory]
    [InlineData("39.95 / (1000 / 30)", 1.1985)]
    [InlineData("2 * (3 + 4) - 1", 13)]
    [InlineData("-5 + 10", 5)]
    public void Expression_evaluator(string expr, double expected)
    {
        Assert.Equal(expected, ExpressionEvaluator.Evaluate(expr), 6);
    }
}

public class PostRulesTests
{
    [Fact]
    public void Too_many_or_invalid_hashtags_are_reported()
    {
        var spec = new PostSpec
        {
            Format = PostFormat.SingleImage,
            Slides = { new SlideSpec { Index = 1 } },
            Caption = "Hook",
            AltText = "alt",
            Hashtags = { "#a", "#b", "#c", "#d", "#e", "#f", "#with space" },
        };
        var issues = PostRules.Instagram(spec, new InstagramConfig());
        Assert.Contains(issues, i => i.Check == "hashtags" && i.Message.Contains("max 5"));
        Assert.Contains(issues, i => i.Message.Contains("#with space"));
    }

    [Fact]
    public void Carousel_needs_at_least_two_slides()
    {
        var spec = new PostSpec { Format = PostFormat.Carousel, Slides = { new SlideSpec { Index = 1 } }, Caption = "x", AltText = "x" };
        Assert.Contains(PostRules.Instagram(spec, new InstagramConfig()), i => i.Check == "slide_count");
    }
}
