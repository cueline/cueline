using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The watermark's own settings: the nine places it can sit, the plate and the type of a mark that
/// says something, and stepping aside while a step's target lies under it.
/// </summary>
public sealed class WatermarkLookTests
{
    /// <summary>
    /// Why: a project asked for a mark in the middle of an edge or of the picture, not only in a
    /// corner. The nine names each give their own column and row, and anything else stops the cut
    /// naming the key, rather than putting the mark somewhere nobody chose.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Nine_positions_and_nothing_else()
    {
        Assert.Equal(9, WatermarkPositions.Names.Count);
        Assert.Equal((0, 0), WatermarkPositions.Parse("top-left"));
        Assert.Equal((1, 0), WatermarkPositions.Parse("top-center"));
        Assert.Equal((1, 1), WatermarkPositions.Parse("center"));
        Assert.Equal((2, 1), WatermarkPositions.Parse("middle-right"));
        Assert.Equal((2, 2), WatermarkPositions.Parse("Bottom-Right"));
        Assert.Equal("center", WatermarkPositions.TextAlign("bottom-center"));
        Assert.Equal("left", WatermarkPositions.TextAlign("middle-left"));

        var wrong = Assert.Throws<RenderException>(() => WatermarkPositions.Parse("bottom-middle"));
        Assert.Contains("look.watermark.position", wrong.Message, StringComparison.Ordinal);
        Assert.Contains("\"bottom-center\"", wrong.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a project asked to set the plate behind the mark (or have none) and its type — family,
    /// size, colour, weight. A mark that sets nothing and sits where it always has must look exactly
    /// as before, so nothing is added to its page then; and a value that could end the CSS rule it is
    /// written into is refused.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_plate_and_the_type_are_the_projects_own_and_nothing_changes_unasked()
    {
        Assert.Equal(string.Empty, Dressing.WatermarkStyle(new WatermarkEntry()));

        var none = Dressing.WatermarkStyle(new WatermarkEntry { Background = "none", Position = "top-left" });
        Assert.Contains("background: transparent; padding: 0;", none, StringComparison.Ordinal);
        Assert.Contains("text-align: left;", none, StringComparison.Ordinal);

        var styled = Dressing.WatermarkStyle(new WatermarkEntry
        {
            Background = "rgba(0,0,0,.3)",
            Font = new WatermarkFontEntry { Family = "Inter", SizePx = 20, Color = "#fff", Weight = "700" },
        });
        Assert.Contains(".mark { background: rgba(0,0,0,.3); font-family: Inter; color: #fff; }", styled, StringComparison.Ordinal);
        Assert.Contains(".title { font-weight: 700; font-size: 20px; }", styled, StringComparison.Ordinal);
        Assert.Contains(".notice { font-size: 15px; }", styled, StringComparison.Ordinal);

        Assert.Throws<CuelineException>(() => Dressing.WatermarkStyle(new WatermarkEntry { Background = "red; } body { display: none" }));
        Assert.Throws<CuelineException>(() => Dressing.WatermarkStyle(new WatermarkEntry { Font = new WatermarkFontEntry { SizePx = 0 } }));
    }

    /// <summary>
    /// Why: a project's mark in the bottom-right corner covered the field a step was typing into.
    /// With "dodge" the mark moves, for that step only, to the first place that covers nothing the
    /// step touches — the other side of the same edge, then the other edge, then the opposite corner —
    /// and a step whose target is elsewhere leaves it where it is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_mark_steps_aside_only_for_the_step_whose_target_is_under_it()
    {
        // A 1280x720 film, a 200x40 mark 32 px from the edges: bottom-right covers x 1048..1248, y 648..688.
        var underTheMark = new ControlBox(0.85, 0.92, 0.1, 0.04);
        var elsewhere = new ControlBox(0.1, 0.1, 0.2, 0.05);
        var alongTheBottom = new ControlBox(0.0, 0.9, 1.0, 0.08);

        var moves = WatermarkDodge.Moves("bottom-right", 32, 200, 40, 1280, 720,
            [
                new CameraTarget(1, 0, 500, [elsewhere], 16 / 9.0),
                new CameraTarget(2, 4000, 4500, [underTheMark], 16 / 9.0),
                new CameraTarget(3, 9000, 9500, [alongTheBottom], 16 / 9.0),
            ],
            12000);

        Assert.Equal(
            [new WatermarkDodge.Move(4000, 9000, "bottom-left"), new WatermarkDodge.Move(9000, 12000, "top-right")],
            moves);
    }

    /// <summary>
    /// Why: everything about the mark has to be settable for one story too — "look.watermark" is read
    /// by the cut, so [CuelineSetting] on a story and a line change it like any other cut-time key,
    /// the new fields included.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_sets_its_own_mark()
    {
        var root = Directory.CreateTempSubdirectory("cueline-watermark-").FullName;

        try
        {
            File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
                { "look": { "watermark": { "notice": { "en": "(c)" }, "position": "bottom-right" } },
                  "lines": { "help": { "look": { "watermark": { "background": "none" } } } } }
                """);

            var config = ProjectConfig.LoadFor(root, new ConfigScope(
                "help",
                new Dictionary<string, string?>
                {
                    ["look.watermark.position"] = "top-center",
                    ["look.watermark.font.sizePx"] = "18",
                    ["look.watermark.dodge"] = "true",
                    ["look.watermark.file"] = "{assets}/logo.png",
                }));

            var mark = config.Look.Watermark!;
            Assert.Equal("top-center", mark.Position);
            Assert.Equal("none", mark.Background);
            Assert.Equal(18, mark.Font!.SizePx);
            Assert.True(mark.Dodge);
            Assert.Equal("{assets}/logo.png", mark.File);
            Assert.Equal("(c)", mark.Notice["en"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
