using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>
/// Read off the source: the desktop assembly is for Windows alone, so these tests cannot load it.
/// </summary>
public sealed class FrameGuardStopSourceTests
{
    /// <summary>
    /// Why: a story's test cannot name or catch a stop thrown as an exception type of Cueline's own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_frame_guard_stops_a_story_with_a_public_exception()
    {
        var desktop = Path.Combine(SourceTree.Root, "src", "desktop", "Cueline.Desktop");
        var sources = Directory.EnumerateFiles(desktop, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText).ToList();

        Assert.True(typeof(CuelineException).IsPublic);
        Assert.Contains(sources, s => s.Contains("static CuelineException Because(", StringComparison.Ordinal));
        Assert.Contains(sources, s => s.Contains("throw FrameGuardStop.Because(", StringComparison.Ordinal));
        Assert.DoesNotContain(sources, s => Regex.IsMatch(s, @"\bclass \w+Exception\b"));
    }
}
