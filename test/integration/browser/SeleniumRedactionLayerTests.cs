using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Cueline.Artifacts;
using Cueline.Selenium;

using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace Cueline.Browser.Tests;

/// <summary>Covering popups, split text and frames on Selenium, against a real headless Chrome.</summary>
[Collection(BrowserCollection.Name)]
public sealed class SeleniumRedactionLayerTests : IDisposable
{
    private const string Secret =
        "<p id='secret' style='position:absolute;left:100px;top:100px;margin:0;font:40px monospace;background:#fff;color:#000'>alice@example.com</p>";

    private static readonly RedactLook Emails = new(RedactLook.Box, "#ff0000", [], ["email"], []);

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-selenium-layers-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: a modal dialog is in the browser's top layer, where no z-index of the covers reaches.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_land_above_a_modal_dialog_shown_again()
    {
        await using var session = await OpenAsync(
            "<dialog id='o' style='margin:0;border:0;padding:0;position:fixed;left:0;top:0;width:700px;height:300px'>" + Secret + "</dialog>",
            Emails);

        for (var i = 0; i < 2; i++)
        {
            Run(session.Driver, "document.getElementById('o').showModal();");
            await session.Stage.RefreshRedactionAsync();
            NextFrame(session.Driver);

            var secret = session.Driver.FindElement(By.Id("secret"));

            Assert.Equal((255, 0, 0), Pixel(session.Driver, secret.Location.X + 3, secret.Location.Y + 3));

            Run(session.Driver, "document.getElementById('o').close();");
        }
    }

    /// <summary>
    /// Why: an address broken by markup or a line break is still the address.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("jan<b>@</b>firma.pl")]
    [InlineData("jan@<br>firma.pl")]
    public async Task Covers_an_address_split_by_markup(string markup)
    {
        await using var session = await OpenAsync(
            $"<p id='mail' style='position:absolute;left:100px;top:100px;margin:0;font:40px monospace;line-height:60px'>{markup}</p>", Emails);

        await session.Stage.RefreshRedactionAsync();
        NextFrame(session.Driver);

        var mail = session.Driver.FindElement(By.Id("mail"));

        Assert.Equal((255, 0, 0), Pixel(session.Driver, mail.Location.X + 3, mail.Location.Y + 30));
    }

    /// <summary>
    /// Why: a frame of a page the story navigates to is filmed from its first frame, before any step
    /// visits it; its covered places belong in the report too.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_a_frame_of_the_next_page_from_its_first_frame_and_counts_it()
    {
        // The frame's own script notes, at its first animation frame, whether the cover was already there.
        const string Inner =
            "<body style='margin:0'>" + Secret +
            "<script>requestAnimationFrame(() => { const c = document.querySelector('#cueline-redact > div');" +
            " window.firstCovered = !!c && c.style.display !== 'none'; });</script>";

        var session = await OpenAsync("<p>nothing yet</p>", Emails);

        try
        {
            session.Driver.Navigate().GoToUrl(Page(
                "<p style='margin:0'>bob@example.org</p><iframe id='in' style='position:absolute;left:0;top:200px;width:800px;height:300px;border:0' srcdoc=\"" +
                System.Net.WebUtility.HtmlEncode(Inner) + "\"></iframe>"));
            session.Driver.SwitchTo().Frame("in");
            NextFrame(session.Driver);

            Assert.Equal(true, Run(session.Driver, "return window.firstCovered;"));

            session.Driver.SwitchTo().DefaultContent();

            // The address in the frame: 200 down, then 100 in.
            Assert.Equal((255, 0, 0), Pixel(session.Driver, 103, 303));

            await session.Stage.RefreshRedactionAsync();
        }
        finally
        {
            await session.DisposeAsync();
        }

        Assert.Equal(2, session.RedactedPlaces);
    }

    /// <summary>
    /// Why: a step inside a frame still covers the main page's data, and stays in its frame.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_step_inside_a_frame_covers_the_main_page_too()
    {
        await using var session = await OpenAsync(
            Secret + "<iframe id='in' style='position:absolute;top:300px' srcdoc=\"<p>carol@example.org</p>\"></iframe>",
            new RedactLook(RedactLook.Box, "#ff0000", [], [], []));

        session.Driver.SwitchTo().Frame("in");

        await session.Stage.RedactAsync([Redaction.Text("email")]);

        Assert.Equal("in", Run(session.Driver, "return window.frameElement.id;"));

        session.Driver.SwitchTo().DefaultContent();

        Assert.Equal((255, 0, 0), Pixel(session.Driver, 103, 103));
    }

    /// <summary>
    /// Why: a film must never show an address in a frame, whether the frame is of the page's own site, of
    /// another one (localhost beside 127.0.0.1) or sandboxed — not even in its first frame.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_film_shows_no_address_in_any_frame_from_the_first_frame()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url("allow-scripts"));
        await session.PlayAsync([Step.Still().Cue("en", "Look."), Step.Still().Cue("en", "Again.")], cancellationToken: TestContext.Current.CancellationToken);
        await session.DisposeAsync();

        foreach (var top in new[] { 100, 300, 500 })
        {
            // Black text is near 0; the magenta clapperboard, the green cover and white are all far above.
            var darkest = await DarkestAsync(session.VideoPath!, 120, top + 20, 290, 34);

            Assert.NotEmpty(darkest);
            Assert.All(darkest, gray => Assert.True(gray >= 90, $"A frame at {top} shows a dark pixel: {gray}."));
            Assert.Contains(await PixelsAsync(session.VideoPath!, 123, top + 37), p => p.G > 200 && p.R < 80 && p.B < 80);
        }
    }

    /// <summary>
    /// Why: no script runs in such a frame, so nothing inside it can be found: it is covered whole, and the film says so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_frame_sandboxed_without_scripts_is_covered_whole_with_a_warning()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url(string.Empty));
        await session.PlayAsync([Step.Still().Cue("en", "Look."), Step.Still().Cue("en", "Again.")], cancellationToken: TestContext.Current.CancellationToken);
        await session.DisposeAsync();

        Assert.Contains(Warnings(session), w => w.StartsWith(site.FrameName, StringComparison.Ordinal));

        var darkest = await DarkestAsync(session.VideoPath!, 120, 520, 290, 34);

        Assert.NotEmpty(darkest);
        Assert.All(darkest, gray => Assert.True(gray >= 90, $"The frame shows a dark pixel: {gray}."));
        Assert.Contains(await PixelsAsync(session.VideoPath!, 123, 537), p => p.G > 200 && p.R < 80 && p.B < 80);
    }

    /// <summary>
    /// Why: a sandboxed frame the story closes was in front of the camera all the same.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_sandboxed_frame_closed_during_the_story_is_still_covered_and_warned_about()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url(string.Empty));
        await session.PlayAsync(
            [
                Step.Still().Cue("en", "Look."),
                Step.Do(() =>
                {
                    Run(session.Driver, "document.querySelector('iframe[sandbox]').remove();");

                    return Task.CompletedTask;
                }).Cue("en", "Closed."),
            ],
            cancellationToken: TestContext.Current.CancellationToken);
        await session.DisposeAsync();

        Assert.Contains(Warnings(session), w => w.Contains(site.FrameName, StringComparison.Ordinal));
        Assert.All(await DarkestAsync(session.VideoPath!, 120, 520, 290, 34), gray => Assert.True(gray >= 90, $"A dark pixel: {gray}."));
    }

    /// <summary>
    /// Why: covering a whole frame must not take the place of the other covers on the page.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_sandboxed_frame_and_another_covered_field_are_both_covered()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url(string.Empty) + "&field=1");
        await session.PlayAsync([Step.Still().Cue("en", "Look.")], cancellationToken: TestContext.Current.CancellationToken);
        await session.DisposeAsync();

        Assert.Contains(Warnings(session), w => w.Contains(site.FrameName, StringComparison.Ordinal));

        foreach (var top in new[] { 500, 620 })
        {
            var darkest = await DarkestAsync(session.VideoPath!, 120, top + 20, 290, 34);

            Assert.NotEmpty(darkest);
            Assert.All(darkest, gray => Assert.True(gray >= 90, $"A frame at {top} shows a dark pixel: {gray}."));
        }
    }

    /// <summary>
    /// Why: with a driver of your own that isolates sites, a frame of another site is filmed uncovered: the film must not pass.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_frame_the_covers_did_not_reach_fails_the_run()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url("allow-scripts"), Isolated);

        var refused = await Assert.ThrowsAsync<CuelineException>(async () => await session.DisposeAsync());

        Assert.Contains("Redaction did not reach the frame", refused.Message, StringComparison.Ordinal);
        Assert.Contains("NOT covered", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a frame a selector covers whole shows nothing, whether or not the covers live in it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_frame_covered_whole_by_a_selector_does_not_fail_the_run()
    {
        using var site = new Site();

        var session = await FilmAsync(site.Url("allow-scripts"), Isolated, "iframe");
        await session.PlayAsync([Step.Still().Cue("en", "Look.")], cancellationToken: TestContext.Current.CancellationToken);

        await session.DisposeAsync();

        foreach (var top in new[] { 100, 300, 500 })
            Assert.All(await DarkestAsync(session.VideoPath!, 120, top + 20, 290, 34), gray => Assert.True(gray >= 90, $"A dark pixel at {top}: {gray}."));
    }

    /// <summary>
    /// Why: a check of the frames that could not be made has to be said, never passed over.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_dialog_open_at_a_picture_is_a_warning_about_the_frames()
    {
        var session = await OpenAsync(Secret, Emails);

        try
        {
            Run(session.Driver, "setTimeout(() => alert('sure?'), 0);");
            var alert = await AlertAsync(session.Driver);

            await session.Stage.RefreshRedactionAsync(TestContext.Current.CancellationToken);
            alert.Accept();
        }
        finally
        {
            await session.DisposeAsync();
        }

        Assert.Contains(Warnings(session), w => w.Contains("could not always be checked", StringComparison.Ordinal)
            && w.Contains("a dialog was open", StringComparison.Ordinal));
    }

    private static async Task<IAlert> AlertAsync(IWebDriver driver)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                return driver.SwitchTo().Alert();
            }
            catch (NoAlertPresentException) when (i < 100)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }
    }

    private static IReadOnlyList<string> Warnings(SeleniumSession session) => ((IStorySession<ISeleniumStage>)session).RedactionWarnings;

    /// <summary>A driver of one's own that leaves Chrome's site isolation on.</summary>
    private static ChromeDriver Isolated(SeleniumOptions options)
    {
        var chrome = new ChromeOptions();
        chrome.AddArgument("--headless=new");
        chrome.AddArgument($"--window-size={options.Width},{options.Height}");
        chrome.AddArgument("--hide-scrollbars");
        chrome.AddArgument("--force-device-scale-factor=1");
        chrome.AddArgument("--site-per-process");

        if (OperatingSystem.IsLinux())
            chrome.AddArgument("--no-sandbox");

        return new ChromeDriver(chrome);
    }

    private async Task<SeleniumSession> FilmAsync(string url, Func<SeleniumOptions, IWebDriver>? driver = null, params string[] selectors)
        => await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 1280,
            Height = 720,
            Url = url,
            Driver = driver,
            VideoDirectory = Directory.CreateDirectory(root).FullName,
            Redact = new RedactLook(RedactLook.Box, "#00ff00", selectors, ["email"], []),
        });

    /// <summary>One pixel of every frame of a video.</summary>
    private static async Task<IReadOnlyList<(int R, int G, int B)>> PixelsAsync(string video, int x, int y)
    {
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg")
        {
            ArgumentList = { "-v", "error", "-i", video, "-vf", $"format=rgb24,crop=1:1:{x}:{y}", "-f", "rawvideo", "-" },
            RedirectStandardOutput = true,
        })!;
        using var bytes = new MemoryStream();

        await ffmpeg.StandardOutput.BaseStream.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        await ffmpeg.WaitForExitAsync(TestContext.Current.CancellationToken);

        var rgb = bytes.ToArray();

        return [.. Enumerable.Range(0, rgb.Length / 3).Select(i => ((int)rgb[i * 3], (int)rgb[(i * 3) + 1], (int)rgb[(i * 3) + 2]))];
    }

    /// <summary>The darkest gray of an area in every frame of a video.</summary>
    private static async Task<IReadOnlyList<int>> DarkestAsync(string video, int x, int y, int width, int height)
    {
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg")
        {
            ArgumentList = { "-v", "error", "-i", video, "-vf", $"format=gray,crop={width}:{height}:{x}:{y}", "-f", "rawvideo", "-" },
            RedirectStandardOutput = true,
        })!;
        using var bytes = new MemoryStream();

        await ffmpeg.StandardOutput.BaseStream.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        await ffmpeg.WaitForExitAsync(TestContext.Current.CancellationToken);

        return [.. bytes.ToArray().Chunk(width * height).Select(frame => (int)frame.Min())];
    }

    /// <summary>
    /// A page on this computer with three frames that each show an address: of its own site, of another
    /// (the same server called localhost) and sandboxed with the given permissions.
    /// </summary>
    private sealed class Site : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();

        public Site()
        {
            _listener.Start();
            _ = ServeAsync();
        }

        private int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        /// <summary>How a warning names a frame of this site.</summary>
        public string FrameName => $"the frame iframe[src=\"http://127.0.0.1:{Port}/frame\"]";

        public string Url(string sandbox) => $"http://127.0.0.1:{Port}/?sandbox={sandbox}";

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            _stop.Dispose();
        }

        private async Task ServeAsync()
        {
            var stop = _stop.Token;

            try
            {
                while (true)
                    _ = AnswerAsync(await _listener.AcceptTcpClientAsync(stop), stop);
            }
            catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                // The test is over.
            }
        }

        private async Task AnswerAsync(TcpClient client, CancellationToken stop)
        {
            using (client)
            {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var request = await reader.ReadLineAsync(stop) ?? string.Empty;

                while (await reader.ReadLineAsync(stop) is { Length: > 0 })
                {
                }

                var path = request.Split(' ').ElementAtOrDefault(1) ?? "/";
                var body = path.StartsWith("/frame", StringComparison.Ordinal)
                    ? "<body style='margin:0;background:#fff'><p style='margin:0;position:absolute;left:20px;top:20px;font:30px monospace'>alice@example.com</p>"
                    : "<body style='margin:0;background:#fff'>" +
                      Frame(100, "/frame", null) +
                      Frame(300, $"http://localhost:{Port}/frame", null) +
                      Frame(500, "/frame", path.Split("sandbox=").ElementAtOrDefault(1)?.Split('&')[0]) +
                      (path.Contains("&field=", StringComparison.Ordinal)
                          ? "<p style='position:absolute;left:120px;top:640px;margin:0;font:30px monospace;color:#000'>dave@example.com</p>"
                          : string.Empty);
                var content = Encoding.UTF8.GetBytes(body);
                var head = $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {content.Length}\r\nConnection: close\r\n\r\n";

                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), stop);
                await stream.WriteAsync(content, stop);
            }
        }

        private static string Frame(int top, string source, string? sandbox)
            => $"<iframe src='{source}'{(sandbox is null ? string.Empty : $" sandbox='{sandbox}'")} " +
               $"style='position:absolute;left:100px;top:{top}px;width:600px;height:100px;border:0'></iframe>";
    }

    private async Task<SeleniumSession> OpenAsync(string body, RedactLook? redact = null)
        => await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 1280,
            Height = 720,
            Url = Page(body),
            Tempo = Tempo.Fast,
            Redact = redact,
            FramesFolder = root,
        });

    private static string Page(string body) => "data:text/html," + Uri.EscapeDataString($"<body style=\"margin:0\">{body}</body>");

    private static object? Run(IWebDriver driver, string script) => ((IJavaScriptExecutor)driver).ExecuteScript(script);

    private static void NextFrame(IWebDriver driver)
        => Run(driver, "return new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r(true))));");

    /// <summary>One pixel of a screenshot taken now, read on a canvas the page never shows.</summary>
    private static (int R, int G, int B) Pixel(IWebDriver driver, int x, int y)
    {
        var png = ((ITakesScreenshot)driver).GetScreenshot().AsByteArray;
        var rgba = ((IJavaScriptExecutor)driver).ExecuteScript(
            """
            const [data, x, y] = arguments;
            return (async () => {
                const img = new Image();
                img.src = 'data:image/png;base64,' + data;
                await img.decode();
                const canvas = document.createElement('canvas');
                canvas.width = img.width;
                canvas.height = img.height;
                const g = canvas.getContext('2d');
                g.drawImage(img, 0, 0);
                return Array.from(g.getImageData(x, y, 1, 1).data);
            })();
            """,
            Convert.ToBase64String(png), x, y) as IReadOnlyList<object>
            ?? throw new InvalidOperationException("The screenshot could not be read.");

        return (Convert.ToInt32(rgba[0], System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToInt32(rgba[1], System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToInt32(rgba[2], System.Globalization.CultureInfo.InvariantCulture));
    }
}
