using Cueline.Artifacts;

using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace Cueline.Selenium;

/// <summary>
/// How a Selenium run is set up. Everything left out comes from the project's <c>cueline.json</c> —
/// the size of the picture, where the story starts, how a target is shown — exactly as on Playwright.
/// </summary>
public sealed record SeleniumOptions : StoryOptions
{
    /// <summary>Where the story starts. Opened before the first step; <c>"url"</c> in cueline.json when left out.</summary>
    public string? Url { get; init; }

    /// <summary>
    /// Whether the browser runs without a window — the default, and what a build machine needs. A film
    /// is recorded from the browser's own frames either way, never from the screen.
    /// </summary>
    public bool Headless { get; init; } = true;

    /// <summary>
    /// The language of the browser's own interface and of <c>Accept-Language</c>, or <c>null</c> for
    /// the machine's. Only for the browser Cueline starts itself.
    /// </summary>
    public string? Locale { get; init; }

    /// <summary>
    /// Starts the browser, for a project that needs a driver of its own — Edge, a remote Grid, a profile,
    /// a proxy. Called once per take: a new take is a fresh browser. Left out, Cueline starts Chrome
    /// through Selenium Manager, which downloads the matching driver itself.
    /// <para>
    /// Recording needs a Chromium browser (Chrome or Edge); a plain test run works in any.
    /// </para>
    /// </summary>
    public Func<SeleniumOptions, IWebDriver>? Driver { get; init; }

    /// <summary>When the page travels to a step's target; <c>look.scroll</c> when left out.</summary>
    public Scroll? Scroll { get; init; }

    /// <summary>A script the application runs before its own on every page, or <c>null</c>. Chromium only.</summary>
    public string? InitScript { get; init; }

    /// <summary>
    /// Chrome, started the way a film wants it: headless unless asked otherwise, at the size of the
    /// picture, with nothing of the machine's own in the way.
    /// </summary>
    public static IWebDriver Chrome(SeleniumOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var chrome = new ChromeOptions();

        if (options.Headless)
            chrome.AddArgument("--headless=new");

        chrome.AddArgument($"--window-size={options.Width ?? CaptureEntry.DefaultWidth},{options.Height ?? CaptureEntry.DefaultHeight}");
        chrome.AddArgument("--hide-scrollbars");
        chrome.AddArgument("--force-device-scale-factor=1");
        chrome.AddArgument("--disable-search-engine-choice-screen");
        chrome.AddArgument("--no-first-run");

        if (options.Locale is { } locale)
        {
            chrome.AddArgument($"--lang={locale}");
            chrome.AddUserProfilePreference("intl.accept_languages", locale);
        }

        // The covers are looked after while the story plays, and WebDriver answers "cancel" to any dialog a
        // command meets unless told to leave it: the application's questions are the story's to answer.
        if (options.VideoDirectory is not null || options.FramesFolder is not null || RunFiles.ReportsFailure)
            chrome.UnhandledPromptBehavior = UnhandledPromptBehavior.Ignore;

        // A frame of another site, or a sandboxed one, would otherwise run in a process of its own, which the
        // scripts registered for the page do not reach: what it shows would be filmed uncovered.
        if (options.VideoDirectory is not null || options.FramesFolder is not null || RunFiles.ReportsFailure)
        {
            chrome.AddArgument("--disable-site-isolation-trials");
            chrome.AddArgument("--disable-features=IsolateOrigins,site-per-process,IsolateSandboxedIframes");
        }

        // A build machine's container: Chrome refuses to start as root without it.
        if (OperatingSystem.IsLinux())
            chrome.AddArgument("--no-sandbox");

        return new ChromeDriver(chrome);
    }
}
