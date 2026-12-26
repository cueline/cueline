using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>Which frames of a short film are read.</summary>
public sealed class SecretScanFramesTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public SecretScanFramesTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: the film fades in from black, and a short still film has no scene change and no three-second
    /// mark, so the frame after the fade and the last one have to be read whatever happens.
    /// </summary>
    [Theory]
    [InlineData("color=c=white:s=320x180:r=30:d=3,fade=t=in:st=0:d=0.3")]
    [InlineData("color=c=black:s=320x180:r=30:d=2[a];color=c=white:s=320x180:r=30:d=1[b];[a][b]concat=n=2:v=1:a=0")]
    [InlineData("color=c=white:s=320x180:r=30:d=0.2")]
    public async Task What_a_short_film_shows_is_found(string source)
    {
        await FfmpegFilm.RequireAsync();
        var film = await FfmpegFilm.DrawAsync(_temp, "film.mp4", source);

        var report = await new SecretScan(new BrightReader()).ScanAsync(film, _temp, TestContext.Current.CancellationToken);

        Assert.True(report.FramesRead >= 1);
        Assert.Single(report.Findings);
    }

    /// <summary>Stands in for OCR: a secret is "read" off any frame that is white rather than black.</summary>
    private sealed class BrightReader : ITextReader
    {
        public string Name => "fake";

        public async Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken)
        {
            var (red, _, _) = await FfmpegFilm.PixelAsync(imagePath, 0, 10, 10);

            return red > 200 ? ["password: Hunter2-fake!"] : [];
        }
    }
}
