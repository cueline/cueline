using Xunit;

namespace Cueline.Playwright.XUnit;

/// <summary>
/// A Playwright story for xUnit: inherit, describe the steps, and the browser is opened, the
/// recording started and stopped, and the test itself inherited. Everything but the attributes is
/// in <see cref="StoryTest{TOptions, TStage}"/>.
/// <para>
/// xUnit has no setup attribute, so the run is opened and closed through <see cref="IAsyncLifetime"/>.
/// Nothing has to be repeated on the story: xUnit finds a test method inherited from another assembly.
/// </para>
/// <para>
/// A plain test run plays classes side by side by default, each with its own browser. Stories that share
/// anything outside their browsers — an account, a tenant, a fixture — turn parallelism off in the test
/// project's <c>xunit.runner.json</c> (<c>"parallelizeTestCollections": false</c>).
/// </para>
/// </summary>
public abstract partial class PlaywrightStoryTest : StoryTest<PlaywrightOptions, IPlaywrightStage>, IAsyncLifetime
{
    /// <summary>Prepares the run; nothing is opened until the fixture is set up.</summary>
    protected PlaywrightStoryTest()
        : base(story => new PlaywrightRun(story))
    {
    }

    /// <summary>The page, for the rare thing no page object covers.</summary>
    protected Microsoft.Playwright.IPage Page => ((PlaywrightRun)Run).Page;
}
