using Spectre.Console;
using Spectre.Console.Rendering;

namespace AiRecept.Tests;

/// <summary>Drives the interactive briefing with scripted key presses, the way a person would answer it.</summary>
[Collection("console")]
public class BriefingTests
{
    [Fact]
    public void Interactive_briefing_collects_everything_the_assignment_lists()
    {
        var keys = new ScriptedKeys();
        keys.Line("Moj brend").Line("@mojbrend").Line("https://mojbrend.hr/").Line("Dobar brend.");
        keys.Line("https://mojbrend.hr/a.html").Line("https://mojbrend.hr/b.html").Line("");                 // products
        keys.Line("Rekreativci 18–40");                                                                      // audience
        keys.Press(ConsoleKey.Spacebar).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar).Press(ConsoleKey.Enter); // goals: 1 and 2
        keys.Press(ConsoleKey.Enter);                                                                        // formats: free choice
        keys.Line("@uzor").Line("Persiranje.").Line("Blagdani").Line("2026-12-01");
        keys.Line("slike/proizvod.png").Press(ConsoleKey.Enter).Line("");                                    // one reference: product_photo

        var original = AnsiConsole.Console;
        try
        {
            AnsiConsole.Console = new ScriptedConsole(keys);
            var b = Briefing.Ask();

            Assert.Equal("Moj brend", b.BrandName);
            Assert.Equal("mojbrend", b.InstagramHandle);
            Assert.Equal("https://mojbrend.hr/", b.WebsiteUrl);
            Assert.Equal("Dobar brend.", b.WhyThisBrand);
            Assert.Equal(new[] { "https://mojbrend.hr/a.html", "https://mojbrend.hr/b.html" }, b.ProductUrls);
            Assert.Equal("Rekreativci 18–40", b.Audience);
            Assert.Equal(2, b.Goals.Count);
            Assert.Empty(b.PreferredFormats);
            Assert.Equal(("@uzor", "Persiranje.", "Blagdani", "2026-12-01"), (b.Inspiration, b.Constraints, b.CampaignContext, b.PlannedPublishDate));
            var input = Assert.Single(b.Inputs);
            Assert.Equal(("slike/proizvod.png", "product_photo"), (input.Path, input.Kind));
            Assert.Equal(0, keys.Left);
        }
        finally
        {
            AnsiConsole.Console = original;
        }
    }

    private sealed class ScriptedKeys : IAnsiConsoleInput
    {
        private readonly Queue<ConsoleKeyInfo> _keys = new();

        public int Left => _keys.Count;

        public ScriptedKeys Line(string text)
        {
            foreach (var ch in text) _keys.Enqueue(new ConsoleKeyInfo(ch, (ConsoleKey)0, false, false, false));
            return Press(ConsoleKey.Enter);
        }

        public ScriptedKeys Press(ConsoleKey key)
        {
            _keys.Enqueue(new ConsoleKeyInfo(key == ConsoleKey.Enter ? '\r' : key == ConsoleKey.Spacebar ? ' ' : '\0', key, false, false, false));
            return this;
        }

        public bool IsKeyAvailable() => _keys.Count > 0;

        public ConsoleKeyInfo? ReadKey(bool intercept) =>
            _keys.TryDequeue(out var k) ? k : throw new InvalidOperationException("Brifing traži više odgovora nego što ih test ima.");

        public Task<ConsoleKeyInfo?> ReadKeyAsync(bool intercept, CancellationToken cancellationToken) => Task.FromResult(ReadKey(intercept));
    }

    /// <summary>An interactive console that writes into memory and reads the scripted keys.</summary>
    private sealed class ScriptedConsole : IAnsiConsole
    {
        private readonly IAnsiConsole _inner;

        public ScriptedConsole(IAnsiConsoleInput input)
        {
            _inner = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.Yes,
                Interactive = InteractionSupport.Yes,
                Out = new AnsiConsoleOutput(new StringWriter()),
            });
            _inner.Profile.Width = 120;
            Input = input;
        }

        public IAnsiConsoleInput Input { get; }
        public Profile Profile => _inner.Profile;
        public IAnsiConsoleCursor Cursor => _inner.Cursor;
        public IExclusivityMode ExclusivityMode => _inner.ExclusivityMode;
        public RenderPipeline Pipeline => _inner.Pipeline;
        public void Clear(bool home) => _inner.Clear(home);
        public void Write(IRenderable renderable) => _inner.Write(renderable);
        public void WriteAnsi(Action<AnsiWriter> action) => _inner.WriteAnsi(action);
    }
}
