using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class ClickMarkTests
{
    /// <summary>A project that says nothing keeps what each kind of run already did: no surprise on upgrade.</summary>
    [Fact]
    public void Is_left_to_the_run_when_the_project_says_nothing()
        => Assert.Null(ClickMark.From(null));

    [Fact]
    public void Can_be_switched_off()
        => Assert.False(ClickMark.From(new ClickEntry { Mark = "none" })!.Shown);

    /// <summary>Asking for the ring without saying how it looks gives the one a browser has always drawn.</summary>
    [Fact]
    public void Takes_the_red_ring_for_what_is_left_out()
        => Assert.Equal(ClickMark.Default, ClickMark.From(new ClickEntry { Mark = "ripple" }));

    [Fact]
    public void Reads_a_colour_and_a_size()
    {
        var mark = ClickMark.From(new ClickEntry { Color = "#F79256", Size = 100 })!;

        Assert.Equal(new ClickMark(0xF7, 0x92, 0x56, 100), mark);
        Assert.Equal("#f79256", mark.Css);
    }

    [Fact]
    public void Reads_the_short_colour_form()
        => Assert.Equal(((byte)0xFF, (byte)0x88, (byte)0x00), HexColor.Required("#f80", "look.click.color"));

    [Theory]
    [InlineData("orange")]
    [InlineData("#12345")]
    [InlineData("#gggggg")]
    public void Refuses_what_is_not_a_colour(string colour)
        => Assert.Throws<CuelineException>(() => ClickMark.From(new ClickEntry { Color = colour }));

    [Theory]
    [InlineData(4)]
    [InlineData(1000)]
    public void Refuses_a_size_that_is_no_mark(int size)
        => Assert.Throws<CuelineException>(() => ClickMark.From(new ClickEntry { Size = size }));

    [Fact]
    public void Refuses_an_unknown_mark()
        => Assert.Throws<CuelineException>(() => ClickMark.From(new ClickEntry { Mark = "sparkle" }));

    /// <summary>The setting reaches the run from cueline.json, under "look", like the highlight does.</summary>
    [Fact]
    public void Is_read_from_cueline_json()
    {
        using var folder = new TempFolder().Created();

        File.WriteAllText(
            Path.Combine(folder, "cueline.json"),
            """{ "look": { "click": { "mark": "ripple", "color": "#f79256", "size": 100 } } }""");

        var mark = ClickMark.From(ProjectConfig.Load(folder).Look.Click);

        Assert.Equal(new ClickMark(0xF7, 0x92, 0x56, 100), mark);
    }

    /// <summary>Just after the press the ring is there, in the mark's colour, premultiplied for a layered window.</summary>
    [Fact]
    public void Draws_a_ring_in_its_colour()
    {
        var mark = new ClickMark(0xF7, 0x92, 0x56, 60);
        var pixels = new int[60 * 60];

        ClickRipple.Draw(mark, 120, pixels);

        var strongest = pixels.MaxBy(p => (uint)p >> 24);
        var alpha = (int)((uint)strongest >> 24);
        Assert.True(alpha > 128, $"alpha {alpha}");
        Assert.InRange((strongest >> 16) & 0xFF, (0xF7 * alpha / 255) - 1, (0xF7 * alpha / 255) + 1);
        Assert.Equal(0, pixels[0]); // the corner is outside every ring
    }

    [Fact]
    public void Leaves_nothing_once_it_has_faded()
    {
        var mark = new ClickMark(0xF7, 0x92, 0x56, 60);
        var pixels = new int[60 * 60];

        ClickRipple.Draw(mark, ClickRipple.DurationMs, pixels);

        Assert.All(pixels, p => Assert.Equal(0, p));
    }

    /// <summary>A browser run without <c>look.click</c> draws the default ring in the brand's accent.</summary>
    [Fact]
    public void A_browser_falls_back_to_the_branded_ring()
    {
        var brand = new BrandEntry { Colors = new BrandColorsEntry { Accent = "#bf8f58" } };

        Assert.Equal(ClickMark.Branded(brand), ClickMark.ForBrowser(null, brand));
        Assert.Equal(ClickMark.None, ClickMark.ForBrowser(new ClickEntry { Mark = "none" }, brand));
        Assert.Null(ClickMark.ForBrowser(null, null));
    }
}
