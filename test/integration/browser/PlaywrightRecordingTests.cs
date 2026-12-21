using System.Diagnostics;
using System.Globalization;

using Cueline.Render;

namespace Cueline.Browser.Tests;

/// <summary>
/// A Playwright take recorded for real, headless: the file it leaves, and what the picture in it is
/// like. Needs ffmpeg; skipped without it.
/// </summary>
public sealed class PlaywrightRecordingTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 400;

    /// <summary>
    /// One-pixel black and white columns down the left half — what a low-bitrate encoder smears to grey
    /// first — and a dark gradient over the right half, which is where banding shows.
    /// </summary>
    private const string Body =
        "<body style=\"margin:0;background:#000\">" +
        "<div style=\"position:absolute;left:0;top:0;width:320px;height:400px;" +
        "background:repeating-linear-gradient(90deg,#000 0 1px,#fff 1px 2px)\"></div>" +
        "<div style=\"position:absolute;left:320px;top:0;width:320px;height:400px;" +
        "background:linear-gradient(90deg,#0a0a14,#1e1e32)\"></div>" +
        "</body>";

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-playwright-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: Playwright's own recorder encoded VP8 at a low bitrate, and every film's boards came out
    /// banded and blocky before the cut ever saw them. A Chromium take is recorded losslessly instead:
    /// a Matroska file at exactly the page's size, holding the clapperboard the cut lines it up by, in
    /// which one-pixel columns stay black and white rather than turning grey.
    /// </summary>
    [Fact]
    public async Task A_playwright_take_is_recorded_losslessly_with_its_clapperboard()
    {
        if (!ScreencastRecording.CanStart("ffmpeg"))
            Assert.Skip("ffmpeg is not on this machine; a lossless recording needs it.");

        var video = Path.Combine(root, "record");

        var session = await PlaywrightSession.StartAsync(new PlaywrightOptions
        {
            Width = Width,
            Height = Height,
            Url = "data:text/html," + Uri.EscapeDataString(Body),
            VideoDirectory = video,
            Tempo = Tempo.Fast,
            SlateHold = TimeSpan.FromMilliseconds(1500),
        });

        try
        {
            await Task.Delay(1500, TestContext.Current.CancellationToken);
        }
        finally
        {
            await session.DisposeAsync();
        }

        var take = Assert.Single(session.Takes);

        Assert.NotNull(take.VideoPath);
        Assert.Equal(".mkv", Path.GetExtension(take.VideoPath));
        Assert.Equal(Path.GetFullPath(video), Path.GetDirectoryName(Path.GetFullPath(take.VideoPath)));
        Assert.NotNull(take.SlateEndedAtMs);

        var found = await new SlateFinder().FindAsync(take.VideoPath, SlateCard.Rgb, TestContext.Current.CancellationToken);

        Assert.NotNull(found);

        // Well after the card came down: the page alone.
        var frame = await FrameAsync(take.VideoPath, found.Value + 800);

        Assert.Equal(Width * Height * 3, frame.Length);

        // The columns, along one row in the middle: each pixel black or white, not a smear of grey.
        var row = Height / 2;
        var crisp = 0;

        for (var x = 8; x < 300; x++)
        {
            var luma = frame[((row * Width) + x) * 3];

            if (luma < 40 || luma > 215)
                crisp++;
        }

        Assert.True(crisp > 280, $"only {crisp} of 292 one-pixel columns stayed black or white");
    }

    /// <summary>One frame of the video at <paramref name="ms"/>, as raw RGB.</summary>
    private static async Task<byte[]> FrameAsync(string path, int ms)
    {
        var start = new ProcessStartInfo("ffmpeg")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in new[]
        {
            "-loglevel", "error", "-ss", (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture), "-i", path,
            "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        using var bytes = new MemoryStream();

        var errors = process.StandardError.ReadToEndAsync();

        await process.StandardOutput.BaseStream.CopyToAsync(bytes);
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, await errors);

        return bytes.ToArray();
    }
}
