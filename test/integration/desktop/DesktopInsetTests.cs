using System.Windows.Automation;

using Cueline.Artifacts;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// <c>InsetSource.Element</c> on a desktop: a control photographed from the living window, with its
/// box. Opens the test window in a corner for a few seconds and never moves the pointer.
/// </summary>
[Trait("Category", "Desktop")]
public sealed class DesktopInsetTests
{
    /// <summary>
    /// Why: the inset is the control with some of the window round it, and the box drawn when the film
    /// is cut lies on the control inside that picture.
    /// </summary>
    [Fact]
    public async Task Photographs_a_control_with_room_and_its_box()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var session = await TestApplication.PhotographedAsync(TestApplication.Folder());

        try
        {
            var label = TestApplication.Label(session);
            var source = InsetSource.Element(() => label);
            var picture = await source.TakeOn!(session.Stage);
            var box = Assert.IsType<PixelRect>(picture.Highlight);

            Assert.True(picture.Width > box.Width && picture.Height > box.Height);
            Assert.InRange(box.X, 0, picture.Width - box.Width);
            Assert.InRange(box.Y, 0, picture.Height - box.Height);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>
    /// Why: a region photographed with a control inside it boxed shows the region, and the box is the
    /// control's, inside it.
    /// </summary>
    [Fact]
    public async Task Photographs_a_region_with_a_control_inside_it_boxed()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var session = await TestApplication.PhotographedAsync(TestApplication.Folder());

        try
        {
            var picture = await InsetSource.Element(() => session.Stage.Window, () => TestApplication.Label(session)).TakeOn!(session.Stage);

            Assert.Equal((TestApplication.Width, TestApplication.Height), (picture.Width, picture.Height));
            Assert.NotNull(picture.Highlight);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }
}

/// <summary>Where a desktop inset is cut from the picture, and reading a story that has one — no desktop needed.</summary>
public sealed class DesktopInsetArithmetic
{
    /// <summary>
    /// Why: as in a browser, a control near the edge keeps all its room — the window slides inside the
    /// picture rather than being cut — and the box follows the control.
    /// </summary>
    [Fact]
    public void Slides_the_window_inside_the_picture_at_its_edge()
    {
        var window = DesktopInsets.Window(new DesktopInsets.Box(5, 10, 40, 20), 20, 480, 300);

        Assert.Equal(new Mark(0, 0, 80, 60), window);
        Assert.Equal(new PixelRect(5, 10, 40, 20), DesktopInsets.Marked(new DesktopInsets.Box(5, 10, 40, 20), window));
    }

    /// <summary>Why: a control partly out of the picture is photographed as far as the picture shows it; one wholly out, not at all.</summary>
    [Fact]
    public void Keeps_a_control_to_the_picture()
    {
        Assert.Equal(new DesktopInsets.Box(0, 0, 30, 20), DesktopInsets.Visible(new DesktopInsets.Box(-10, -5, 40, 25), 480, 300));
        Assert.Null(DesktopInsets.Visible(new DesktopInsets.Box(500, 10, 40, 20), 480, 300));
        Assert.Null(DesktopInsets.Marked(new DesktopInsets.Box(300, 200, 10, 10), new Mark(0, 0, 80, 60)));
    }

    /// <summary>
    /// Why: <c>cueline describe</c> and <c>cueline render</c> read a story before any application is
    /// open, so naming a control for an inset must not touch it — the function is only called when the
    /// picture is taken.
    /// </summary>
    [Fact]
    public void A_story_with_a_control_inset_is_read_without_the_application()
    {
        var story = StoryReader.Read(typeof(WithAControlInset));

        Assert.Contains("\"capture\"", StepsFile.ToJson(story), StringComparison.Ordinal);
    }

    private sealed class WithAControlInset
    {
        private readonly DesktopRun run = new(typeof(WithAControlInset));

        private IEnumerable<Step> Story() =>
        [
            Step.Still()
                .Cue("en", "The window.")
                .Inset(InsetSource.Element(() => run.Stage.Window), InsetPosition.Right),
            Step.Still()
                .Cue("en", "Its label.")
                .Inset(InsetSource.Element(
                    () => run.Stage.Window,
                    () => run.Stage.Window.FindFirst(TreeScope.Descendants, Condition.TrueCondition))),
        ];
    }
}
