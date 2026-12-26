using Cueline.Artifacts;

namespace Cueline.Cli;

/// <summary>
/// Everything <c>cueline init</c> decides about a new project — from its flags, or from the questions
/// it asks. Left as it is, it is the project <c>cueline init</c> has always written.
/// </summary>
internal sealed record InitOptions
{
    /// <summary>The project's name — its namespace, assembly and project file — or <c>null</c> to take it from the folder.</summary>
    public string? Name { get; init; }

    /// <summary>What it films.</summary>
    public FilmTarget Target { get; init; } = FilmTarget.Web;

    /// <summary>What its tests are written in.</summary>
    public TestFramework Framework { get; init; } = TestFramework.XUnit;

    /// <summary>What drives the browser, for a web project.</summary>
    public BrowserDriver Driver { get; init; } = BrowserDriver.Playwright;

    /// <summary>
    /// Where the story starts: the address of your web application, or the program of your desktop one.
    /// <c>null</c> leaves it to be filled in: the story is written all the same, and says what is missing
    /// when it is played.
    /// </summary>
    public string? Start { get; init; }

    /// <summary>The languages the films are made in.</summary>
    public IReadOnlyList<string> Languages { get; init; } = ["en"];

    /// <summary>Who reads each language: an engine and a voice.</summary>
    public IReadOnlyDictionary<string, VoiceEntry> Voices { get; init; } =
        new Dictionary<string, VoiceEntry>(StringComparer.Ordinal) { ["en"] = new("piper", "en_US-ljspeech-high") };

    /// <summary>
    /// Whether films say their narration is AI-generated, as the person answered; <c>null</c> when
    /// nobody was asked, and the setting is left out.
    /// </summary>
    public bool? MarkAiNarration { get; init; }

    /// <summary>How the thing a step is about to touch is shown.</summary>
    public Highlight Highlight { get; init; } = Highlights.Default;

    /// <summary>When the page travels to it.</summary>
    public Scroll Scroll { get; init; } = Scrolls.Default;

    /// <summary>The mark a click leaves, or <c>null</c> to keep each kind of run's own default.</summary>
    public ClickEntry? Click { get; init; }

    /// <summary>Width of the picture, and so of the film.</summary>
    public int Width { get; init; } = 1280;

    /// <summary>Height of the picture, and so of the film.</summary>
    public int Height { get; init; } = 800;

    /// <summary>Where finished films go, or <c>null</c> for <c>artifacts/films</c> at the root of the repository.</summary>
    public string? Films { get; init; }

    /// <summary>How many days the cache keeps what it has not used; 0 keeps everything.</summary>
    public int RetentionDays { get; init; } = CacheEntry.DefaultRetentionDays;

    /// <summary>
    /// The command that plays the stories, for a project whose stories are not in a .NET assembly —
    /// <c>npx playwright test</c> — or <c>null</c> for a .NET project, which needs none.
    /// </summary>
    public string? TestCommand { get; init; }

    /// <summary>Whether a start was given: an address, or a program.</summary>
    public bool HasStart => CleanStart(Start) is not null;

    /// <summary>
    /// A start as it was typed, without the quotes a path copied from Explorer comes in, or <c>null</c>
    /// for nothing.
    /// </summary>
    public static string? CleanStart(string? start)
        => start?.Trim().Trim('"', '\'').Trim() is { Length: > 0 } clean ? clean : null;

    /// <summary>
    /// Refuses a combination nothing can be made of, before anything is written.
    /// </summary>
    /// <exception cref="CuelineException">The combination, and what to choose instead.</exception>
    public InitOptions Checked()
    {
        CheckTarget();
        CheckLanguages();
        CheckPicture();

        if (RetentionDays < 0)
            throw new CuelineException("The cache cannot keep things for a negative number of days. 0 keeps everything.");

        CheckVoices();

        _ = ClickMark.From(Click);

        return this;
    }

    /// <summary>The driver and the start have to fit what is filmed.</summary>
    private void CheckTarget()
    {
        if (Target == FilmTarget.Desktop && Driver == BrowserDriver.Selenium)
            throw new CuelineException("--driver selenium is for web stories; a desktop project drives no browser. Leave --driver out, or use --target web.");

        if (Target == FilmTarget.Web && HasStart && !IsWebAddress(CleanStart(Start)))
            throw new CuelineException($"'{Start}' is not an address a browser can open. Give a full one, starting with https:// or http://.");
    }

    private static bool IsWebAddress(string? start)
        => Uri.TryCreate(start, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void CheckLanguages()
    {
        if (Languages.Count == 0)
            throw new CuelineException("A project needs at least one language.");
    }

    private void CheckPicture()
    {
        if (Width is < 64 or > 7680 || Height is < 64 or > 4320)
            throw new CuelineException($"{Width}x{Height} is not a picture size a film can have. Try 1280x800 or 1920x1080.");
    }

    private void CheckVoices()
    {
        foreach (var language in Languages.Where(l => !Voices.ContainsKey(l)))
            throw new CuelineException($"Nobody reads '{language}': it has no voice.");
    }
}
