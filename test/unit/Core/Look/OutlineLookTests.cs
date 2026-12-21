using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// <c>"look": { "outline": ... }</c>: the colour, width, hold and fade of the frame the outline
/// highlight draws round a step's target.
/// </summary>
public sealed class OutlineLookTests : IDisposable
{
    private readonly TempFolder root = new();

    /// <summary>
    /// Why: a project that says nothing in "look.outline" must film exactly what it filmed before the key
    /// existed — the red frame, three pixels wide, held 1100 ms and faded over 380 ms.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_project_that_says_nothing_keeps_the_frame_it_always_had()
    {
        var look = OutlineLook.From(null);

        Assert.Equal(OutlineLook.Default, look);
        Assert.Equal(("#ff3b30", 3, 1100, 380), (look.Css, look.WidthPx, look.HoldMs, look.FadeMs));
        Assert.Equal(OutlineLook.Default, OutlineLook.From(new OutlineEntry()));
    }

    /// <summary>
    /// Why: the page script keeps its own copy of the defaults for a page lit without a frame handed in;
    /// if it drifted from <see cref="OutlineLook.Default"/>, the same project would draw two frames.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_page_script_has_the_same_defaults()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "core", "Cueline", "Browser", "look.js"));

        Assert.Contains(
            "var OUTLINE_DEFAULT = { color: \"#ff3b30\", widthPx: 3, holdMs: 1100, fadeMs: 380 };",
            script,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: each field is optional on its own; one the project writes is used and every other one stays
    /// as it was, so changing the hold does not quietly change the colour.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_what_is_written_and_keeps_the_rest()
    {
        var all = OutlineLook.From(new OutlineEntry { Color = "#0A84FF", WidthPx = 5, HoldMs = 2000, FadeMs = 600 });
        Assert.Equal(new OutlineLook(0x0A, 0x84, 0xFF, 5, TimeSpan.FromMilliseconds(2000), TimeSpan.FromMilliseconds(600)), all);

        var hold = OutlineLook.From(new OutlineEntry { HoldMs = 2500 });
        Assert.Equal(OutlineLook.Default with { Hold = TimeSpan.FromMilliseconds(2500) }, hold);

        var shortColour = OutlineLook.From(new OutlineEntry { Color = "#0a0" });
        Assert.Equal("#00aa00", shortColour.Css);

        Assert.Equal(
            new Dictionary<string, object> { ["color"] = "#0a84ff", ["widthPx"] = 5, ["holdMs"] = 2000, ["fadeMs"] = 600 },
            all.Script);
    }

    /// <summary>
    /// Why: the frame follows the brand like the click ring does — the accent when the project declares
    /// one and names no colour of its own — while a project without an accent keeps the red, and a colour
    /// written in "look.outline" always wins.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Takes_the_brands_accent_only_when_one_is_declared()
    {
        var branded = new BrandEntry { Colors = new BrandColorsEntry { Accent = "#123456" } };

        Assert.Equal("#ff3b30", OutlineLook.From(null, null).Css);
        Assert.Equal("#ff3b30", OutlineLook.From(null, new BrandEntry { Name = "Acme" }).Css);
        Assert.Equal("#123456", OutlineLook.From(null, branded).Css);
        Assert.Equal("#abcdef", OutlineLook.From(new OutlineEntry { Color = "#abcdef" }, branded).Css);
    }

    /// <summary>
    /// Why: a colour that is not one stops the run with the key in the message — a typo would otherwise
    /// film a whole story in a colour nobody chose.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#gggggg")]
    public void Refuses_what_is_not_a_colour(string colour)
    {
        var error = Assert.Throws<CuelineException>(() => OutlineLook.From(new OutlineEntry { Color = colour }));

        Assert.Contains("\"look.outline.color\"", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a negative time, a frame with no width or a width that covers the target is a mistake, not a
    /// look; the run stops and names the key rather than drawing nonsense.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("widthPx", 0)]
    [InlineData("widthPx", 41)]
    [InlineData("holdMs", -1)]
    [InlineData("fadeMs", -1)]
    [InlineData("fadeMs", 60_001)]
    public void Refuses_a_number_out_of_range(string key, int value)
    {
        var entry = key switch
        {
            "widthPx" => new OutlineEntry { WidthPx = value },
            "holdMs" => new OutlineEntry { HoldMs = value },
            _ => new OutlineEntry { FadeMs = value },
        };

        var error = Assert.Throws<CuelineException>(() => OutlineLook.From(entry));

        Assert.Contains($"\"look.outline.{key}\"", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: zero is a choice, not a mistake — a frame that never holds or vanishes at once must be allowed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Allows_no_hold_and_no_fade()
        => Assert.Equal(OutlineLook.Default with { Hold = TimeSpan.Zero, Fade = TimeSpan.Zero }, OutlineLook.From(new OutlineEntry { HoldMs = 0, FadeMs = 0 }));

    /// <summary>
    /// Why: the frame is drawn while the story is recorded, so it may differ per line and per story
    /// ([CuelineSetting("look.outline.holdMs", "2000")]) but not per variant, which only re-cuts a
    /// recording that already has its frames in it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Is_a_recording_key_set_per_line_and_per_story_but_not_per_variant()
    {
        foreach (var path in new[] { "look.outline", "look.outline.color", "look.outline.widthPx", "look.outline.holdMs", "look.outline.fadeMs" })
        {
            var key = ConfigKeys.Find(path)!;
            Assert.True(key.PerStory, path);
            Assert.True(key.PerLine, path);
            Assert.False(key.PerVariant, path);
        }

        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            {
              "look": { "highlight": "outline", "outline": { "color": "#0a84ff", "fadeMs": 500 } },
              "lines": { "admin": { "look": { "outline": { "widthPx": 4 } } } },
              "variants": { "short": { "look": { "outline": { "holdMs": 1 } } } }
            }
            """);

        var file = ProjectConfig.LoadFor(root, new ConfigScope());
        var line = ProjectConfig.LoadFor(root, new ConfigScope("admin"));
        var story = ProjectConfig.LoadFor(
            root, new ConfigScope("admin", new Dictionary<string, string?> { ["look.outline.holdMs"] = "2000" }));

        Assert.Equal(new OutlineLook(0x0A, 0x84, 0xFF, 3, TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(500)), OutlineLook.From(file.Look.Outline));
        Assert.Equal(new OutlineLook(0x0A, 0x84, 0xFF, 4, TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(500)), OutlineLook.From(line.Look.Outline));
        Assert.Equal(new OutlineLook(0x0A, 0x84, 0xFF, 4, TimeSpan.FromMilliseconds(2000), TimeSpan.FromMilliseconds(500)), OutlineLook.From(story.Look.Outline));

        var variant = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope(Variant: "short")));
        Assert.Contains("look.outline", variant.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a desktop draws the frame itself, as pixels; it has to be in the project's colour, and the
    /// default must stay the red frame the desktop has always drawn.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_desktop_draws_the_frame_in_its_colour()
    {
        const int width = 160, height = 120;
        var target = new TargetBox(60, 40, 50, 30);
        var plain = new int[width * height];
        var defaulted = new int[width * height];
        var blue = new int[width * height];

        LightPicture.Outline(width, height, target, plain);
        LightPicture.Outline(width, height, target, defaulted, OutlineLook.Default);
        LightPicture.Outline(width, height, target, blue, new OutlineLook(0, 0, 0xFF, 3, TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(380)));

        Assert.Equal(plain, defaulted);

        var strongest = blue.MaxBy(p => (uint)p >> 24);
        Assert.True((uint)strongest >> 24 > 128);
        Assert.Equal(0, (strongest >> 16) & 0xFF); // no red
        Assert.True((strongest & 0xFF) > 128); // blue
    }

    /// <summary>Removes the project written for a test.</summary>
    public void Dispose() => root.Dispose();

    private static string RepositoryRoot() => SourceTree.Root;
}
