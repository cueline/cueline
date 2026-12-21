using System.Text.Json;
using System.Text.Json.Nodes;

using OpenQA.Selenium;
using OpenQA.Selenium.DevTools;

namespace Cueline.Selenium;

/// <summary>
/// One take's recording of a Chromium browser Selenium drives: the page's own frames, as the browser
/// paints them, written into a video by ffmpeg — <see cref="ScreencastRecording"/>, over Selenium's
/// DevTools session.
/// <para>
/// <b>Why the screencast, and not the screen.</b> It is what the Playwright package records Chromium
/// with — the same recorder, the same frames — so a Selenium film and a Playwright film of one story
/// look alike. It works headless, on a build machine with no display, and it never films the desktop:
/// no notification, no other window and no real mouse can get into the picture, which is the whole
/// trouble with recording a screen. The price is Chromium only (Chrome, Edge): WebDriver itself has no
/// way to stream a page, and Firefox's BiDi has no screencast yet. A recording asked of any other
/// browser says so instead of producing nothing.
/// </para>
/// </summary>
internal static class Screencast
{
    /// <summary>
    /// The DevTools session of a Chromium driver, or a plain explanation of why this browser cannot be
    /// recorded.
    /// </summary>
    public static DevToolsSession SessionOf(IWebDriver driver)
    {
        if (driver is not IDevTools devTools)
            throw new CuelineException(
                $"{driver.GetType().Name} cannot be recorded. A Selenium film is recorded from the browser's own " +
                "screencast, which only Chromium has: use ChromeDriver or EdgeDriver (headless works). Plain test " +
                "runs work in every browser — only filming needs Chromium.");

        return devTools.GetDevToolsSession();
    }

    /// <summary>
    /// Starts recording the page into <paramref name="directory"/>, at <paramref name="width"/> by
    /// <paramref name="height"/>, <paramref name="fps"/> frames a second.
    /// </summary>
    public static Task<ScreencastRecording> StartAsync(
        DevToolsSession session, string ffmpegPath, string directory, string name, int width, int height, int fps)
        => ScreencastRecording.StartAsync(
            async (method, parameters) => await session.SendCommand(method, Node(parameters)),
            ex => ex is WebDriverException or InvalidOperationException or JsonException,
            recording =>
            {
                void OnEvent(object? sender, DevToolsEventReceivedEventArgs e)
                {
                    if (e is { DomainName: "Page", EventName: "screencastFrame" })
                        recording.Frame(e.EventData);
                }

                session.DevToolsEventReceived += OnEvent;

                return () => session.DevToolsEventReceived -= OnEvent;
            },
            ffmpegPath,
            directory,
            name,
            width,
            height,
            fps,
            "a Selenium story");

    /// <summary>A command's parameters as Selenium sends them. Only the plain values a screencast uses.</summary>
    private static JsonObject Node(IReadOnlyDictionary<string, object> parameters)
    {
        var node = new JsonObject();

        foreach (var (key, value) in parameters)
        {
            node[key] = value switch
            {
                int number => JsonValue.Create(number),
                string text => JsonValue.Create(text),
                bool flag => JsonValue.Create(flag),
                double number => JsonValue.Create(number),
                _ => throw new ArgumentException($"A DevTools parameter of type {value.GetType().Name} is not expected.", nameof(parameters)),
            };
        }

        return node;
    }
}
