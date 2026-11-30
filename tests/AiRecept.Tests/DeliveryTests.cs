using AiRecept.Config;
using AiRecept.Core;
using AiRecept.Images;
using AiRecept.Llm;
using AiRecept.Models;
using AiRecept.Phases;
using AiRecept.Prompts;

namespace AiRecept.Tests;

/// <summary>
/// The delivery must never lose media: a fresh copy of a finished run (ZIP, git clone) has no renders in 04_create,
/// and "run … --from deliver" used to delete the delivered slides and reel and still report success.
/// </summary>
[Collection("console")]
public sealed class DeliveryTests : IDisposable
{
    private const string Slide = "Objava_1_slika/objava1_slajd_01.png";
    private const string Reel = "Objava_2_reel-video/objava2_reel.mp4";
    private static readonly byte[] OldSlide = { 1, 2, 3 }, OldReel = { 4, 5, 6, 7 };

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "airecept-test-" + Guid.NewGuid().ToString("N"));
    private readonly RunContext _ctx;

    public DeliveryTests()
    {
        // a finished run without renders and without ffmpeg, with an earlier delivery in place
        var cfg = new AppConfig { Video = new VideoConfig { FfmpegPath = "nema-ffmpega" } };
        _ctx = new RunContext(Path.Combine(_dir, "runs", "test"), _dir, cfg);
        Directory.CreateDirectory(Path.Combine(_dir, "prompts"));
        File.WriteAllText(Path.Combine(_dir, "prompts", "system.md"), "test");

        Json.Save(BriefPhase.BriefPath(_ctx), new Brief { BrandName = "Test", InstagramHandle = "test", WebsiteUrl = "https://test.hr/" });
        Json.Save(ResearchPhase.ResultPath(_ctx), new ResearchResult());
        Json.Save(AnalysisPhase.ResultPath(_ctx), new BrandAnalysis());
        Json.Save(PlanPhase.ResultPath(_ctx), new ContentPlan
        {
            Posts = { new PostConcept { Number = 1, Format = PostFormat.SingleImage }, new PostConcept { Number = 2, Format = PostFormat.Reel } },
        });
        Json.Save(ReviewPhase.ResultPath(_ctx), new ReviewReport
        {
            Posts = { new PostReviewLog { PostNumber = 1 }, new PostReviewLog { PostNumber = 2, Audio = "AAC stereo 48 kHz" } },
        });
        Json.Save(PostProducer.SpecPath(_ctx, 1), Spec(1, PostFormat.SingleImage));
        Json.Save(PostProducer.SpecPath(_ctx, 2), Spec(2, PostFormat.Reel));

        Put(Slide, OldSlide);
        Put(Reel, OldReel);
        Put("preview.html", OldSlide);
        Put("stara_mapa/ostatak.txt", OldSlide);
    }

    private static PostSpec Spec(int n, PostFormat format) => new()
    {
        PostNumber = n, Format = format, Caption = "Opis", AltText = "Alt",
        Slides = { new SlideSpec { Index = 1, Template = SlideTemplate.Cover, Background = BackgroundStyle.BrandSolid, Headline = "Naslov", DurationSeconds = 2 } },
    };

    private string Delivered(string file) => Path.Combine(_ctx.DeliveryDir, file);
    private string Staging => Path.Combine(_ctx.RunDir, "06_delivery.new");

    private void Put(string file, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Delivered(file))!);
        File.WriteAllBytes(Delivered(file), content);
    }

    private Task DeliverAsync() => new DeliverPhase(Array.Empty<IPhase>()).RunAsync(_ctx, new PhaseServices
    {
        Llm = new LlmGateway(_ctx, new AgentProvider(_ctx.Config.Llm, _ctx.LlmDir)),
        Prompts = new PromptLibrary(Path.Combine(_dir, "prompts")),
        Images = new ProceduralImageGenerator(),
    }, CancellationToken.None);

    [Fact]
    public async Task Missing_renders_are_rebuilt_and_replace_the_old_delivery()
    {
        await DeliverAsync();
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(Delivered(Slide)).Take(4)); // a real, new PNG
        var html = File.ReadAllText(Delivered("preview.html"));
        Assert.Contains($"src=\"{Slide}\"", html);
        Assert.Contains($"<video src=\"{Reel}\"", html);
        Assert.False(Directory.Exists(Delivered("stara_mapa"))); // leftovers of the old delivery are gone
        Assert.False(Directory.Exists(Staging));
    }

    [Fact]
    public async Task Reel_of_the_previous_delivery_survives_when_it_cannot_be_rendered_here()
    {
        await DeliverAsync();
        Assert.Equal(OldReel, File.ReadAllBytes(Delivered(Reel)));
        Assert.Contains("sa zvukom", File.ReadAllText(Delivered("Objava_2_reel-video/objava.md")));
    }

    [Fact]
    public async Task Existing_renders_are_used_as_they_are()
    {
        File.WriteAllBytes(PostProducer.SlidePath(_ctx, 1, 1), new byte[] { 9, 9 });
        File.WriteAllBytes(PostProducer.SlidePath(_ctx, 2, 1), new byte[] { 8, 8 });
        File.WriteAllBytes(PostProducer.VideoPath(_ctx, 2), new byte[] { 7, 7 });
        await DeliverAsync();
        Assert.Equal(new byte[] { 9, 9 }, File.ReadAllBytes(Delivered(Slide)));
        Assert.Equal(new byte[] { 7, 7 }, File.ReadAllBytes(Delivered(Reel)));
    }

    [Theory]
    [InlineData("spec")]   // unreadable specification of the second post
    [InlineData("slides")] // a post without slides must not be reported as delivered
    public async Task Failed_delivery_leaves_the_previous_one_untouched(string problem)
    {
        if (problem == "spec") File.WriteAllText(PostProducer.SpecPath(_ctx, 2), "{ nije json");
        else Json.Save(PostProducer.SpecPath(_ctx, 2), new PostSpec { PostNumber = 2, Format = PostFormat.Reel });

        await Assert.ThrowsAnyAsync<Exception>(DeliverAsync);

        Assert.Equal(OldSlide, File.ReadAllBytes(Delivered(Slide)));
        Assert.Equal(OldReel, File.ReadAllBytes(Delivered(Reel)));
        Assert.Equal(OldSlide, File.ReadAllBytes(Delivered("preview.html")));
        Assert.True(File.Exists(Delivered("stara_mapa/ostatak.txt")));
        Assert.False(Directory.Exists(Staging));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
