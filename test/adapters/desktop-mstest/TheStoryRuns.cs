using Cueline.Desktop;
using Cueline.Desktop.MSTest;

namespace Cueline.Adapter.Desktop.MSTest.Tests;

/// <summary>
/// One desktop story, to answer the one question a compiler cannot: does MSTest find and run a test
/// method a desktop story inherited from another assembly?
/// <para>
/// <c>[TestClass]</c> is here because it has to be, the same way NUnit needs <c>[TestFixture]</c>. The window is the one built in
/// <c>test/adapters/desktop-window</c>, so this can fail for no reason but the test framework.
/// Windows only: there is no desktop to open anywhere else.
/// </para>
/// <para>
/// Why it exists: an adapter whose inherited test is never found fails the worst way — the suite
/// reports success and the story simply never ran.
/// </para>
/// </summary>
[TestClass]
public sealed class TheStoryRuns : DesktopStoryTest
{
    private const string Title = "cueline adapter";

    protected override DesktopOptions Options => new()
    {
        Launch = Path.Combine(AppContext.BaseDirectory, "window", "Cueline.Adapter.Window.exe"),

        // Small, because a CI runner's screen is 1024x768 and the default picture is 1920x1080:
        // the window has to fit on the screen before the story can play at all.
        Width = 640,
        Height = 400,
    };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A window."),
        Step.Do(TheWindowOpenedAsync),
    ];

    /// <summary>A step that can only pass if the story really ran: it asks Windows what is on screen.</summary>
    private Task TheWindowOpenedAsync()
    {
        var title = Stage.Window.Current.Name;

        if (title != Title)
            throw new CuelineException($"The story is looking at '{title}', not at the adapter's window.");

        return Task.CompletedTask;
    }
}
