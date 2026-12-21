namespace Cueline.Tests;

public sealed class LookTests
{
    /// <summary>Same reason as the cursor's script: the name is a string, not a symbol.</summary>
    [Fact]
    public void Ships_the_script_it_injects()
    {
        var script = BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Look);

        Assert.Contains("__cuelineLook", script);
        Assert.Contains("scrollTo", script);
        Assert.Contains("light", script);
        Assert.Contains("release", script);
    }

    [Fact]
    public void Injects_nothing_but_itself()
    {
        var script = BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Look);

        Assert.DoesNotContain("import ", script);
        Assert.DoesNotContain("require(", script);
        Assert.DoesNotContain("src=", script);
    }

    [Fact]
    public void Does_nothing_when_nobody_is_watching()
    {
        var hidden = IPlaywrightLook.Hidden;

        Assert.True(hidden.ScrollToAsync(null!, TimeSpan.FromMilliseconds(100)).IsCompletedSuccessfully);
        Assert.True(hidden.LightAsync(null!).IsCompletedSuccessfully);
        Assert.True(hidden.ReleaseAsync().IsCompletedSuccessfully);
    }
}
