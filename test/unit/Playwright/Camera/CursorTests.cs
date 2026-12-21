namespace Cueline.Tests;

public sealed class CursorTests
{
    /// <summary>
    /// The script is looked up by a name assembled from a folder and a file name. Renaming either
    /// breaks nothing at compile time and everything partway through a recording — after the speech
    /// has been paid for.
    /// </summary>
    [Fact]
    public void Ships_the_script_it_injects()
    {
        var script = BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Cursor);

        Assert.Contains("__cuelineCursor", script);
        Assert.Contains("moveTo", script);
        Assert.Contains("press", script);
        Assert.Contains("release", script);
    }

    /// <summary>
    /// The script is dropped into somebody else's application. Anything it pulls in from outside
    /// would be a dependency that application never agreed to.
    /// </summary>
    [Fact]
    public void Injects_nothing_but_itself()
    {
        var script = BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Cursor);

        Assert.DoesNotContain("import ", script);
        Assert.DoesNotContain("require(", script);
        Assert.DoesNotContain("src=", script);
    }

    [Fact]
    public void Does_nothing_when_nobody_is_watching()
    {
        var hidden = ICursor.Hidden;

        Assert.True(hidden.MoveToAsync(10, 10, TimeSpan.FromMilliseconds(100)).IsCompletedSuccessfully);
        Assert.True(hidden.PressAsync().IsCompletedSuccessfully);
        Assert.True(hidden.ReleaseAsync().IsCompletedSuccessfully);
    }
}
