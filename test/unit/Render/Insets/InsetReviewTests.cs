using System.Reflection;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Render;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// What the review of insets and clips found: loading stories against another Playwright, the room
/// round a photographed element, the frame on a white page, the size budget of a side panel, and
/// filming an HTML clip the same way on a slow machine as on a fast one.
/// </summary>
public sealed class InsetReviewTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-review-{Guid.NewGuid():N}");

    public InsetReviewTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: a project on a NEWER Microsoft.Playwright than the tool used to load a second Playwright
    /// beside ours, so a story passing a Func&lt;ILocator&gt; while it is read failed with "Method not
    /// found". Whatever version is asked for, the tool's own copy is the answer, with a warning when
    /// the versions differ.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Answers_any_Playwright_version_with_the_tool_s_own_and_says_when_they_differ()
    {
        var ours = typeof(IPage).Assembly;

        var newer = StoryAssembly.SharedPlaywright(new AssemblyName("Microsoft.Playwright, Version=99.0.0.0"), out var warning);
        var same = StoryAssembly.SharedPlaywright(ours.GetName(), out var none);
        var other = StoryAssembly.SharedPlaywright(new AssemblyName("Newtonsoft.Json, Version=13.0.0.0"), out _);

        Assert.Same(ours, newer);
        Assert.Contains("99.0.0.0", warning);
        Assert.Same(ours, same);
        Assert.Null(none);
        Assert.Null(other);
    }

    /// <summary>
    /// Why: an element near the edge of the page used to lose its room on that side — the crop was
    /// cut, not moved — so the element sat off-centre with neighbours bitten off. The window keeps
    /// its size and slides to stay on the page; only a window larger than the page is cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Slides_the_window_round_an_element_instead_of_cutting_it_at_the_edge()
    {
        Assert.Equal((280.0, 160.0), InsetWindow.Along(300, 120, 20, 1280));
        Assert.Equal((0.0, 160.0), InsetWindow.Along(5, 120, 20, 1280));
        Assert.Equal((1120.0, 160.0), InsetWindow.Along(1150, 120, 20, 1280));
        Assert.Equal((0.0, 1280.0), InsetWindow.Along(0, 1300, 20, 1280));
        Assert.Equal(20, InsetSource.DefaultPadding);
    }

    /// <summary>
    /// Why: a side panel used to be as tall as the film less its margins before its caption, frame and
    /// shadow were added — so a tall picture with a caption ran off the bottom. Everything round the
    /// picture comes out of the budget, and the caption is photographed at the very width the picture
    /// is cut to.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Takes_the_caption_frame_and_shadow_out_of_a_side_panel_s_height()
    {
        var look = new InsetLook();

        var bare = look.ContentBox(1920, 1080, 0.3, "right");
        var captioned = look.ContentBox(1920, 1080, 0.3, "right", captionWidth: 566, captionHeight: 60);

        // 1080 less two margins of 32, less a 5-pixel frame top and bottom; then less the caption.
        Assert.Equal((566, 1006), bare);
        Assert.Equal((566, 946), captioned);

        // A margin narrower than the shadow is widened to it, so the shadow is never off the film.
        Assert.Equal((566, 1046), (look with { MarginPx = 0 }).ContentBox(1920, 1080, 0.3, "left"));
    }

    /// <summary>
    /// Why: a small element was blown up to fill the frame and came out soft. A picture taken during
    /// the run is shown no larger than the page showed it — at a device scale factor of two, at half
    /// its pixels.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_shows_a_captured_picture_larger_than_the_page_did()
    {
        var small = Graph(Layer() with { PictureWidth = 100, PictureHeight = 40 });
        var dense = Graph(Layer() with { PictureWidth = 200, PictureHeight = 80, Density = 2 });

        Assert.Contains("scale=w=100:h=40:", small);
        Assert.Contains("scale=w=100:h=40:", dense);
    }

    /// <summary>
    /// Why: a white frame on a white page was invisible. The frame now has a thin darker outline round
    /// it and a soft shadow on every side; the outline can be turned off.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Outlines_the_frame_so_it_shows_on_a_white_page()
    {
        Assert.Contains("pad=iw+2:ih+2:1:1:color=0xd0d7de", Graph(Layer()));
        Assert.DoesNotContain("0xd0d7de", Graph(Layer(), new InsetLook { OutlinePx = 0 }));
        Assert.Equal("#112233", InsetLook.From(new InsetLookEntry { Outline = "#123" }).Outline);
        Assert.Throws<RenderException>(() => InsetLook.From(new InsetLookEntry { Dim = 2 }));
    }

    /// <summary>
    /// Why: with dimming turned off nothing round the element is darkened — only the box is drawn.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Darkens_nothing_when_dimming_is_off()
    {
        var graph = Graph(
            Layer() with { Highlight = new PixelRect(10, 10, 20, 20), PictureWidth = 100, PictureHeight = 50 },
            new InsetLook { Dim = 0 });

        Assert.DoesNotContain("t=fill", graph);
        Assert.Contains("color=0xf43f5e", graph);
    }

    /// <summary>
    /// Why: a clip spliced in is not part of any take's recording. The check for the clapperboard
    /// must look at the head of the take, not at the clip before it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Looks_for_the_clapperboard_at_the_take_not_at_a_clip_before_it()
    {
        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 5000, Clip: "intro.mp4", ClipStep: 1), new FilmSegment(1, 0, 3000)],
            [],
            [],
            8000);

        var window = Assert.Single(SlateLeakCheck.Windows(plan));

        Assert.True(window.FromMs >= 5000, $"The window starts at {window.FromMs}, inside the clip.");
    }

    /// <summary>
    /// Why: CSS animations run on the browser's real clock until they are paused, and the first frame
    /// used to carry however long the page took to load — so a slow machine filmed the opening
    /// already part way through. Filmed twice, once with the page left alone for most of a second
    /// before the first frame, the frames must be the same.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Films_an_html_clip_the_same_however_long_the_page_takes_to_load()
    {
        var page = Path.Combine(folder, "clip.html");
        await File.WriteAllTextAsync(
            page,
            """
            <!DOCTYPE html><html><head><style>
            html,body{margin:0;background:#fff}
            .box{position:absolute;left:0;top:40px;width:60px;height:60px;background:#e11d48;animation:go 1s linear both}
            @keyframes go{from{transform:translateX(0)}to{transform:translateX(300px)}}
            </style></head><body><div class="box"></div></body></html>
            """,
            TestContext.Current.CancellationToken);

        var fast = Path.Combine(folder, "fast");
        var slow = Path.Combine(folder, "slow");

        try
        {
            await Photographer.FramesAsync(Photographer.UrlFor(page), fast, 400, 140, 500, 10);
            await Photographer.FramesAsync(Photographer.UrlFor(page), slow, 400, 140, 500, 10, () => Task.Delay(800));
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
        {
            Assert.Skip("Chromium is not installed for Playwright on this machine.");
        }

        foreach (var frame in new[] { "frame-00000.png", "frame-00002.png", "frame-00004.png" })
        {
            var a = File.ReadAllBytes(Path.Combine(fast, frame));
            var b = File.ReadAllBytes(Path.Combine(slow, frame));

            Assert.True(a.AsSpan().SequenceEqual(b), $"{frame} differs between a page that loaded at once and one that took 800 ms.");
        }

        var first = File.ReadAllBytes(Path.Combine(fast, "frame-00000.png"));
        var fifth = File.ReadAllBytes(Path.Combine(fast, "frame-00004.png"));

        Assert.False(first.AsSpan().SequenceEqual(fifth), "The animation should move between the first frame and the fifth.");
    }

    private static string Graph(InsetLayer layer, InsetLook? look = null)
        => new Cutter(new CutOptions { Insets = [layer], InsetLook = look ?? new InsetLook() })
            .Filters(new FilmPlan([new FilmSegment(1, 0, 10_000)], [], [], 10_000), new Dictionary<int, int> { [1] = 0 });

    private static InsetLayer Layer() => new(1, 1000, 2000, "inset.png", false, "top-right", 0.3);
}
