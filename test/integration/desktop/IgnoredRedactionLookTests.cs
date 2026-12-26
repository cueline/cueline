using System.IO;

using Cueline.Desktop;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>What <c>look.redact</c> asks for that a desktop film cannot do.</summary>
[Trait("Category", "Desktop")]
public sealed class IgnoredRedactionLookTests
{
    /// <summary>
    /// Why: selectors and patterns cover nothing on a desktop, and a silent report would let the data be published.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Selectors_and_patterns_are_warned_about_and_counted_as_nothing_covered()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var frames = TestApplication.Folder();

        try
        {
            await using var session = await DesktopSession.StartAsync(
                new DesktopOptions
                {
                    Launch = Path.Combine(AppContext.BaseDirectory, "window", "Cueline.Adapter.Window.exe"),
                    Width = TestApplication.Width,
                    Height = TestApplication.Height,
                    Left = TestApplication.Left,
                    Top = TestApplication.Top,
                    FramesFolder = frames,
                    Highlight = Highlight.None,
                    FrameGuard = FrameGuardMode.Warn,
                    Redact = new RedactLook(RedactLook.Box, "#ff0000", [".secret-field"], ["\\d{11}"], []),
                },
                TestContext.Current.CancellationToken);
            IStorySession<IDesktopStage> run = session;

            Assert.Equal(0, session.RedactedPlaces);
            Assert.Collection(
                run.RedactionWarnings,
                warning => Assert.Contains("\".secret-field\"", warning, StringComparison.Ordinal),
                warning => Assert.Contains("\"\\d{11}\"", warning, StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(frames))
                Directory.Delete(frames, recursive: true);
        }
    }
}
