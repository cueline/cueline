using Cueline.Artifacts;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>The scan of what is published beside a film, on a machine that reads no text in pictures.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class ScanBesideTests
{
    /// <summary>
    /// Why: pictures nobody read must not pass for pictures that showed nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(Scan.Warn)]
    [InlineData(Scan.Fail)]
    public async Task Says_the_pictures_were_not_scanned_when_there_is_no_text_recognition(string mode)
    {
        using var console = new ConsoleCapture();

        await Scan.BesideAsync(mode, new SecretScanEntry(), [], ["step-01.png"], "en", _ => (null, "no OCR"));

        Assert.Contains("1 picture(s) not scanned", console.Error, StringComparison.Ordinal);
    }
}
