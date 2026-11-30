using AiRecept.Rendering;
using SkiaSharp;

namespace AiRecept.Tests;

public class TypographyTests
{
    [Fact]
    public void Lines_are_balanced_so_no_word_is_left_alone()
    {
        const string text = "Pošaljite prijatelju koji uvijek pita koji protein uzeti.";
        using var fonts = new FontSet(new Dictionary<string, string>(), "");
        var style = new TextStyle { MaxSize = 24, MinSize = 24 };
        TextLayoutResult Fit(float width) => TextLayout.Fit(text, new SKRect(0, 0, width, 600), style, fonts);

        // a box that is only a little too narrow for one line (font-independent: the system font differs per machine)
        var lines = Fit(Fit(5000).MaxLineWidth * 0.95f).Lines;
        Assert.Equal(2, lines.Count);
        Assert.True(lines[1].Runs.Count >= 3, string.Join(" / ", lines.Select(l => string.Join(" ", l.Runs.Select(r => r.Text)))));
    }

    [Fact]
    public void One_letter_words_move_to_the_next_line()
    {
        Assert.Equal("čips od slanutka i riže", TextLayout.KeepUnitsTogether("čips od slanutka i riže"));
        Assert.Equal("U jednoj mjerici", TextLayout.KeepUnitsTogether("U jednoj mjerici"));
        Assert.Equal("Što je u **jednoj mjerici**?", TextLayout.KeepUnitsTogether("Što je u **jednoj mjerici**?")); // markup stays intact
    }

    [Fact]
    public void Punctuation_after_a_marker_box_does_not_touch_it()
    {
        using var fonts = new FontSet(new Dictionary<string, string>(), "");
        TextLayoutResult Fit(SKColor? marker) => TextLayout.Fit("Koji okus **birate**?", new SKRect(0, 0, 2000, 200),
            new TextStyle { MaxSize = 100, MinSize = 100, Marker = marker }, fonts);
        float Gap(TextLayoutResult l) => l.Lines[0].Runs[^1].X - (l.Lines[0].Runs[^2].X + l.Lines[0].Runs[^2].Width);
        Assert.Equal(0, Gap(Fit(null)), 2);
        Assert.True(Gap(Fit(SKColors.Black)) > 16); // wider than the 0.16 em padding of the box
    }
}

public class CutoutTests
{
    private static readonly SKColor Green = new(38, 73, 33), Red = new(200, 45, 30);

    private static SKBitmap Photo(int size, Func<int, int, SKColor> pixel)
    {
        var bmp = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            bmp.SetPixel(x, y, pixel(x, y));
        return bmp;
    }

    private static bool In(int x, int y, int x0, int y0, int x1, int y1) => x >= x0 && x < x1 && y >= y0 && y < y1;

    private static IEnumerable<SKColor> Pixels(SKBitmap b) =>
        from y in Enumerable.Range(0, b.Height) from x in Enumerable.Range(0, b.Width) select b.GetPixel(x, y);

    [Fact]
    public void Grey_floor_shadow_under_a_coloured_box_becomes_translucent()
    {
        using var photo = Photo(200, (x, y) => In(x, y, 60, 40, 140, 160) ? Red : In(x, y, 50, 150, 150, 172) ? new SKColor(190, 190, 190) : SKColors.White);
        using var cut = ImageOps.CutOutWhiteBackground(photo);
        Assert.DoesNotContain(Pixels(cut), c => c.Alpha > 120 && Math.Abs(c.Red - c.Green) < 12 && c.Red > 120); // no opaque grey left
        Assert.True(cut.GetPixel(cut.Width / 2, cut.Height / 2) == Red);
    }

    [Fact]
    public void Near_white_halo_above_a_dark_box_is_removed_together_with_specks()
    {
        using var photo = Photo(200, (x, y) =>
            In(x, y, 60, 60, 140, 160) ? Green
            : In(x, y, 60, 48, 140, 60) ? new SKColor(247, 247, 247)  // JPEG halo
            : In(x, y, 100, 20, 102, 22) ? new SKColor(240, 240, 240) // speck
            : SKColors.White);
        using var cut = ImageOps.CutOutWhiteBackground(photo);
        Assert.InRange(cut.Height, 100, 110); // the box and the crop margin, nothing above it
    }

    [Fact]
    public void Highlight_on_a_light_lid_belongs_to_the_product()
    {
        using var photo = Photo(200, (x, y) =>
            In(x, y, 60, 60, 140, 80) ? new SKColor(213, 213, 213)    // silver lid
            : In(x, y, 60, 54, 140, 60) ? new SKColor(247, 247, 247)  // highlight on its rim
            : In(x, y, 60, 80, 140, 160) ? new SKColor(204, 186, 168) // beige jar
            : SKColors.White);
        using var cut = ImageOps.CutOutWhiteBackground(photo);
        Assert.InRange(cut.Height, 104, 116); // 106 px product including the highlight
        Assert.True(cut.GetPixel(cut.Width / 2, 8).Alpha > 200);
    }
}
