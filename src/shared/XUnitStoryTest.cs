using System.ComponentModel;

using Xunit;

// The members every xUnit story base class shares, compiled into each of the three xUnit packages: each
// names its own class here through the constant its project file defines, and keeps its declaration, base
// class, constructor and class documentation in its own file. Where a member's documentation differs between
// a browser and an application, #if picks the right one.
#if CUELINE_PLAYWRIGHT
namespace Cueline.Playwright.XUnit;

public abstract partial class PlaywrightStoryTest
#elif CUELINE_SELENIUM
namespace Cueline.Selenium.XUnit;

public abstract partial class SeleniumStoryTest
#elif CUELINE_DESKTOP
namespace Cueline.Desktop.XUnit;

public abstract partial class DesktopStoryTest
#else
#error Define CUELINE_PLAYWRIGHT, CUELINE_SELENIUM or CUELINE_DESKTOP in the project that compiles this file.
#endif
{
    /// <summary>Plays the story. Inherited, so a story declares no test of its own.</summary>
    [Fact]
    public Task Plays() => PlayStoryAsync(TestContext.Current.CancellationToken);

#if CUELINE_DESKTOP
    /// <summary>Opens the application. xUnit calls this before each story; nothing else should.</summary>
#else
    /// <summary>Opens the browser. xUnit calls this before each story; nothing else should.</summary>
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task SetUpStoryAsync() => SetUpStoryCoreAsync(TestContext.Current.CancellationToken);

#if CUELINE_DESKTOP
    /// <summary>Closes the application, which finishes the video. xUnit calls this after each story; nothing else should.</summary>
#else
    /// <summary>Closes the browser, which finishes the video. xUnit calls this after each story; nothing else should.</summary>
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task TearDownStoryAsync() => TearDownStoryCoreAsync();

    ValueTask IAsyncLifetime.InitializeAsync() => new(SetUpStoryAsync());

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await TearDownStoryAsync();

        GC.SuppressFinalize(this);
    }
}
