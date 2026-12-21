using Microsoft.Playwright;

namespace Cueline.Cli;

/// <summary>
/// Takes a still of a page.
/// <para>
/// Used for the things a film carries that no application drew: the card at the head of it, and the
/// mark in its corner. Both want a title in the right language, a typeface, and a corner that is
/// actually round — and ffmpeg can draw none of those without a build that has freetype and a font
/// found by path, which a build machine reliably does not have.
/// </para>
/// <para>
/// A browser can, and there is already one here: Cueline cannot do anything at all without it. So
/// these are written as HTML, which is also the form anyone can change without learning a filter
/// language.
/// </para>
/// </summary>
internal static class Photographer
{
    /// <summary>
    /// Photographs a page and writes a PNG.
    /// </summary>
    /// <param name="url">What to photograph. A <c>file://</c> address or a data URL.</param>
    /// <param name="outputPath">Where the picture goes.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    /// <param name="selector">
    /// The one element to photograph, or <c>null</c> for the whole viewport. Given one, the picture
    /// is exactly that element's box — which is what a mark wants, because transparent margin around
    /// it would push it away from the corner it was asked to sit in.
    /// </param>
    /// <param name="transparent">
    /// Whether the page's own backdrop is left out. Without it a PNG comes back fully opaque, and
    /// a mark meant to sit over a film arrives as a white slab.
    /// </param>
    internal static async Task ShootAsync(
        string url,
        string outputPath,
        int width,
        int height,
        string? selector = null,
        bool transparent = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright, new());

        var page = await browser.NewPageAsync(new()
        {
            ViewportSize = new() { Width = width, Height = height },
        });

        await page.GotoAsync(url);

        // Fonts arrive after the first paint, and a card photographed before they do is the same
        // card in a different typeface. Waiting on the document's own promise rather than on
        // a guessed delay: it resolves when there is nothing left to load.
        await page.EvaluateAsync("() => document.fonts?.ready ?? true");

        if (selector is null)
            await page.ScreenshotAsync(new() { Path = outputPath, OmitBackground = transparent });
        else
            await page.Locator(selector).ScreenshotAsync(new() { Path = outputPath, OmitBackground = transparent });
    }

    /// <summary>
    /// Playwright's own Chromium, or else the Chrome or Edge installed on the machine, headless.
    /// <para>
    /// A project on Selenium never downloads Playwright's browsers — Selenium Manager drives the
    /// installed one — yet its cut still photographs cards and films HTML clips. Without this, its
    /// first render with a clip stopped on Playwright's "run playwright install" banner.
    /// </para>
    /// </summary>
    internal static async Task<IBrowser> LaunchAsync(IPlaywright playwright, BrowserTypeLaunchOptions options)
    {
        try
        {
            return await playwright.Chromium.LaunchAsync(options);
        }
        catch (PlaywrightException own) when (own.Message.Contains("Executable doesn't exist", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var channel in new[] { "chrome", "msedge" })
            {
                try
                {
                    var installed = new BrowserTypeLaunchOptions(options) { Channel = channel };

                    return await playwright.Chromium.LaunchAsync(installed);
                }
                catch (PlaywrightException)
                {
                    // Not installed either: the next one, and Playwright's own message if none is.
                }
            }

            throw;
        }
    }

    /// <summary>
    /// Films a page — an animation written in HTML and CSS — frame by frame, into a video.
    /// <para>
    /// Frame by frame rather than with the browser's own recorder, which starts a second or two late
    /// and at whatever rate the machine manages: an animation recorded that way loses its opening and
    /// stutters on a slow build server. Here time does not pass on its own. Every CSS animation and
    /// transition is paused and moved to the moment of each frame, and the page's clock — timers,
    /// <c>requestAnimationFrame</c>, <c>Date</c> — is advanced by exactly one frame between pictures.
    /// So the same page makes the same video on any machine, however long the photographs take.
    /// </para>
    /// </summary>
    /// <param name="url">The page.</param>
    /// <param name="outputPath">Where the video goes (mp4).</param>
    /// <param name="width">Viewport width — the film's.</param>
    /// <param name="height">Viewport height.</param>
    /// <param name="ms">How much of the animation to film.</param>
    /// <param name="fps">Frames per second — the film's.</param>
    /// <param name="temporary">A folder for the frames, emptied afterwards.</param>
    /// <param name="ffmpeg">The ffmpeg to join the frames with.</param>
    internal static async Task FilmAsync(
        string url,
        string outputPath,
        int width,
        int height,
        int ms,
        int fps,
        string temporary,
        string ffmpeg = FfmpegCommands.Ffmpeg)
    {
        var frames = Path.Combine(temporary, $"cueline-frames-{Guid.NewGuid():N}");
        Directory.CreateDirectory(frames);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        try
        {
            await FramesAsync(url, frames, width, height, ms, fps);

            await Render.ExternalTool.RunAsync(
                ffmpeg,
                [
                    "-y", "-v", "error",
                    "-framerate", fps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "-i", Path.Combine(frames, "frame-%05d.png"),
                    // Lossless, like a recording: the cut encodes the film once, at the project's
                    // settings; a lossy clip would be a second generation that bands the gradients.
                    .. FfmpegProcess.LosslessOutput,
                    Path.GetFullPath(outputPath),
                ],
                input: null,
                CancellationToken.None);
        }
        finally
        {
            Directory.Delete(frames, recursive: true);
        }
    }

    /// <summary>
    /// Photographs a page frame by frame into a folder, as <c>frame-00000.png</c> and on. The part of
    /// <see cref="FilmAsync"/> that decides what is in each frame.
    /// </summary>
    /// <param name="afterLoad">
    /// Called once the page has loaded and before the first frame — a test's way of letting real time
    /// pass where a slow machine would, to prove that none of it reaches the pictures.
    /// </param>
    internal static async Task FramesAsync(
        string url, string frames, int width, int height, int ms, int fps, Func<Task>? afterLoad = null)
    {
        Directory.CreateDirectory(frames);

        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        // Animations run on the main thread, where pausing and seeking them takes effect before the
        // next picture. Left to the compositor, a paused animation could still be photographed a frame
        // along — the same page came out a few pixels apart on two runs.
        await using var browser = await LaunchAsync(playwright, new() { Args = ["--disable-threaded-animation"] });

        var page = await browser.NewPageAsync(new()
        {
            ViewportSize = new() { Width = width, Height = height },
        });

        // Installed before the page loads, so the page's scripts never see time pass on their own.
        await page.Clock.InstallAsync(new() { TimeDate = DateTime.UnixEpoch });
        await page.GotoAsync(url);
        await page.EvaluateAsync("() => document.fonts?.ready ?? true");

        if (afterLoad is not null)
            await afterLoad();

        var count = Math.Max(1, (int)Math.Ceiling(ms * fps / 1000.0));
        var step = 1000.0 / fps;

        for (var i = 0; i < count; i++)
        {
            await page.EvaluateAsync(SeekAnimations, i * step);
            await page.ScreenshotAsync(new()
            {
                Path = Path.Combine(frames, $"frame-{i:00000}.png"),
            });

            await page.Clock.RunForAsync((long)Math.Round((i + 1) * step) - (long)Math.Round(i * step));
        }
    }

    /// <summary>
    /// Moves every animation on the page to one moment of the film.
    /// <para>
    /// An animation starts at the frame it is first seen in: those already there when the page loads
    /// at the first frame, one a script starts later at the frame that script ran in. Never by how far
    /// it had run on its own — CSS animations keep the browser's real clock until they are paused, so
    /// that would carry however long the page took to load straight into the picture, and a slow
    /// machine would film the opening already halfway through.
    /// </para>
    /// </summary>
    private const string SeekAnimations =
        """
        t => {
          const seen = (window.__cuelineSeen ??= new WeakMap());
          for (const animation of document.getAnimations()) {
            if (!seen.has(animation)) seen.set(animation, t);
            animation.pause();
            animation.currentTime = Math.max(0, t - seen.get(animation));
          }
        }
        """;

    /// <summary>A local file as an address a browser will open.</summary>
    internal static string UrlFor(string path) => new Uri(Path.GetFullPath(path)).AbsoluteUri;
}
