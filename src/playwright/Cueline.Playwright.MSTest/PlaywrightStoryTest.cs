using System.ComponentModel;

namespace Cueline.Playwright.MSTest;

/// <summary>
/// A Playwright story for MSTest: inherit, describe the steps, and the browser is opened, the
/// recording started and stopped, and the test itself inherited. Everything but the attributes is
/// in <see cref="StoryTest{TOptions, TStage}"/>.
/// <para>
/// <c>[TestClass]</c> has to be repeated on each story: MSTest will not pick up a class whose only test
/// method is inherited from another assembly.
/// </para>
/// </summary>
[TestClass]
public abstract class PlaywrightStoryTest : StoryTest<PlaywrightOptions, IPlaywrightStage>
{
    /// <summary>Prepares the run; nothing is opened until the fixture is set up.</summary>
    protected PlaywrightStoryTest()
        : base(story => new PlaywrightRun(story))
    {
    }

    /// <summary>The test's context, set by MSTest: its token stops the story on a timeout or an abort.</summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>The page, for the rare thing no page object covers.</summary>
    protected Microsoft.Playwright.IPage Page => ((PlaywrightRun)Run).Page;

    /// <summary>Plays the story. Inherited, so a story declares no test of its own.</summary>
    [TestMethod]
    public Task Plays() => PlayStoryAsync(TestContext.CancellationToken);

    /// <summary>Opens the browser. MSTest calls this before each story; nothing else should.</summary>
    [TestInitialize]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task SetUpStoryAsync() => SetUpStoryCoreAsync(TestContext.CancellationToken);

    /// <summary>Closes the browser, which finishes the video. MSTest calls this after each story; nothing else should.</summary>
    [TestCleanup]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task TearDownStoryAsync() => TearDownStoryCoreAsync();
}
