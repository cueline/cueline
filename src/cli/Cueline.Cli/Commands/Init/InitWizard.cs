using System.Globalization;
using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// The questions <c>cueline init</c> asks at a keyboard, one at a time, each with an answer already
/// filled in — so a person who presses Enter all the way down gets exactly the project
/// <c>cueline init</c> writes without asking, and one who knows what they want says so without
/// learning a single flag.
/// </summary>
internal static partial class InitWizard
{
    /// <summary>
    /// Asks, and hands back the project to write — or <c>null</c> when the answer to "write it?" was no.
    /// </summary>
    /// <param name="terminal">Where the questions go and the answers come from.</param>
    /// <param name="target">The folder the project will be written into, to say so up front.</param>
    /// <param name="suggestedName">The name taken from the folder, offered as the first answer.</param>
    /// <param name="machine">Asked what else could read a language; nothing is suggested when left out.</param>
    public static InitOptions? Ask(Terminal terminal, string target, string suggestedName, IMachine? machine = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        var output = terminal.Out;

        output.WriteLine($"This makes a new Cueline project in {target}.");
        output.WriteLine("Each question has a suggestion in [brackets]; press Enter to take it.");
        output.WriteLine();

        var name = Init.Identifier(terminal.Ask("Project name (the namespace and the .csproj)", suggestedName));

        output.WriteLine();

        var kind = AskTarget(terminal);

        output.WriteLine();

        var frameworks = new List<(string, string)>
        {
            ("xunit", "xUnit v3, what most .NET projects use"),
            ("nunit", "NUnit"),
            ("mstest", "MSTest"),
        };

        var framework = TestFrameworks.Parse(terminal.Choose("Which test framework are the tests written in?", frameworks));

        output.WriteLine();

        string start;

        if (kind == FilmTarget.Web)
        {
            var address = terminal.Ask(
                "Address the story starts at: your application (leave empty to set \"url\" in cueline.json later)",
                string.Empty,
                a => a.Length == 0 || (Uri.TryCreate(a, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    ? null
                    : "Type a full address, starting with https:// or http://, or leave it empty.");

            start = InitOptions.CleanStart(address) ?? address;
        }
        else
        {
            start = AskProgram(terminal);
        }

        output.WriteLine();

        var filming = AskFilming(terminal, kind, machine);

        var options = filming with
        {
            Name = name,
            Target = kind,
            Framework = framework,
            Start = start,
        };

        output.WriteLine();
        Summarise(options, target, output);
        output.WriteLine();

        if (terminal.Confirm("Write the project?"))
            return options;

        output.WriteLine("Nothing was written.");

        return null;
    }

    /// <summary>
    /// The questions for a test project Cueline is being added to — only what the project does not
    /// already say. Its name, its namespace and its test framework are read from the project file, and
    /// what it films is known by now, so what is left is the films themselves, and whether to add an
    /// example story to start from: for the web which library drives the browser, for the desktop
    /// which program to start.
    /// </summary>
    /// <param name="terminal">Where the questions go and the answers come from.</param>
    /// <param name="exampleFiles">The files the example would be, to name them in the question.</param>
    /// <param name="driverChosen">
    /// Told the driver as soon as it is answered, before any other question — so a driver the project
    /// cannot take is refused there, not after the questions about the films.
    /// <c>null</c> when the project leaves no choice (an npm project is on Playwright Test): nothing is asked.
    /// Never asked for a desktop story, which drives no browser.
    /// </param>
    /// <param name="target">What the stories film; the answers carry it, and for the desktop the program in <see cref="InitOptions.Start"/>.</param>
    public static (InitOptions Options, bool Example) AskToAdd(
        Terminal terminal, string exampleFiles, Action<BrowserDriver>? driverChosen, FilmTarget target = FilmTarget.Web, IMachine? machine = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        var output = terminal.Out;

        output.WriteLine("Each question has a suggestion in [brackets]; press Enter to take it.");
        output.WriteLine();

        var driver = BrowserDriver.Playwright;
        string? start = null;

        if (target == FilmTarget.Desktop)
        {
            start = AskProgram(terminal);
            output.WriteLine();
        }
        else if (driverChosen is not null)
        {
            driver = AskDriver(terminal);
            driverChosen(driver);
            output.WriteLine();
        }

        var filming = AskFilming(terminal, target, machine) with { Driver = driver, Start = start };

        output.WriteLine();

        var films = target == FilmTarget.Web
            ? "a first look at your application's start page"
            : filming.HasStart ? $"it starts {start} and films its window" : "a first look at your application's window";
        var example = terminal.Confirm($"Add an example story to start from ({exampleFiles}; {films})?");

        return (filming, example);
    }

    /// <summary>What the project will film: a web application, or a Windows desktop application.</summary>
    public static FilmTarget AskTarget(Terminal terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        return terminal.Choose("What will you film?",
        [
            ("web", "a web application, in a browser driven by Playwright"),
            ("desktop", "a Windows desktop application, through UI Automation"),
        ]) == "desktop" ? FilmTarget.Desktop : FilmTarget.Web;
    }

    /// <summary>
    /// The program a desktop story starts, or nothing yet; one that would not start on this machine is
    /// said so, and kept — it may be built later, or start elsewhere.
    /// </summary>
    private static string AskProgram(Terminal terminal)
    {
        var typed = terminal.Ask(
            "Program to start: your application (leave empty to set Launch in the story later)",
            string.Empty);
        var start = InitOptions.CleanStart(typed) ?? typed;

        if (start.Length > 0 && Missing(start) is { } absent)
            terminal.Out.WriteLine($"  Note: {absent} The story will not start until it does; you can change Launch later.");

        return start;
    }

    /// <summary>
    /// Which library drives the browser: Playwright, the default, or Selenium WebDriver. Asked first,
    /// because it decides the packages and the example, and nothing about the films depends on it.
    /// </summary>
    public static BrowserDriver AskDriver(Terminal terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        return Drivers.Parse(terminal.Choose(Drivers.Question, Drivers.Choices));
    }

    /// <summary>
    /// The questions about the films themselves — languages and voices, the look, the picture, where
    /// films go and how long the cache keeps things — asked the same way for a new project and for
    /// one Cueline is added to.
    /// </summary>
    private static InitOptions AskFilming(Terminal terminal, FilmTarget kind, IMachine? machine)
    {
        var output = terminal.Out;

        var languages = Languages(terminal.Ask(
                "Languages to make the films in, separated by commas (en, pl, de, ...)",
                "en",
                a => Languages(a) is null
                    ? "Type language codes such as en, pl or en-GB, separated by commas."
                    : null))!;

        var voices = new Dictionary<string, VoiceEntry>(StringComparer.Ordinal);

        foreach (var language in languages)
        {
            output.WriteLine();

            if (machine is not null
                && VoiceAdvisor.AdviseAsync(machine, Language.Parse(language)).GetAwaiter().GetResult() is { Suggestion: not null } advice)
                output.WriteLine($"  {advice.Reason}.");

            var engine = terminal.Choose($"Who reads '{language}'? (the speech engine)", VoiceChoices.Engines);
            if (VoiceChoices.KeyNote(engine) is { } key)
                output.WriteLine($"  {engine} needs a key. Cueline reads {key}. It never goes in cueline.json.");

            var suggestion = VoiceChoices.Suggest(engine, Language.Parse(language));
            if (suggestion.Length == 0 && VoiceChoices.VoiceNote(engine) is { } note)
                output.WriteLine($"  {note}");

            var voice = terminal.Ask(
                $"Voice for '{language}' ({engine})",
                suggestion,
                a => a.Length > 0 ? null : $"Type the name of a {engine} voice for '{language}'.");

            if (VoiceChoices.Caution(engine, voice) is { } caution)
                output.WriteLine($"  {caution}");

            voices[language] = new VoiceEntry(engine, voice);
        }

        output.WriteLine();

        // Every engine offered above synthesizes its voice, so the question always applies.
        var markAiNarration = terminal.Confirm("Mark in the film that its narration is AI-generated?");

        output.WriteLine();

        var highlight = Highlights.Parse(terminal.Choose("How is the thing a step is about to touch shown?",
        [
            ("dim", "the rest of the screen darkens and a light glides to it"),
            ("outline", "a red frame appears around it and fades; the smallest films"),
            ("none", "only the cursor"),
        ]));

        var scroll = Scrolls.Default;

        if (kind == FilmTarget.Web)
        {
            output.WriteLine();

            scroll = Scrolls.Parse(terminal.Choose("When does the page scroll to it?",
            [
                ("when-needed", "only when it is off screen; the picture stays still otherwise"),
                ("center", "always to the middle of the screen, even when it is already in view"),
            ]));
        }

        output.WriteLine();

        var mark = terminal.Choose("What does a click leave on the screen?",
        [
            ("ripple", "a ring that widens and fades, so the viewer sees what was pressed"),
            ("none", "nothing; only the pointer"),
        ]);

        ClickEntry? click = mark == "none"
            ? new ClickEntry { Mark = "none" }
            : new ClickEntry
            {
                Mark = "ripple",
                Color = terminal.Ask("Colour of the ring, as #rrggbb", ClickMark.Default.Css, a => HexColor.IsWritten(a) ? null : "Type a colour as #rrggbb or #rgb, e.g. #ff3b30."),
            };

        // A browser run draws the default ring without being told, so saying so in the file changes
        // nothing — and leaving it out keeps Enter-all-the-way identical to 'cueline init --yes'. A
        // desktop run draws nothing unless told, so there it is always written.
        if (kind == FilmTarget.Web && click.Mark == "ripple"
            && string.Equals(click.Color, ClickMark.Default.Css, StringComparison.OrdinalIgnoreCase))
            click = null;

        output.WriteLine();

        var size = terminal.Ask(
            "Size of the picture, and so of the film, as width x height",
            "1280x800",
            a => Size(a) is null ? "Type it as width x height, e.g. 1280x800 or 1920x1080." : null);

        var (width, height) = Size(size)!.Value;

        output.WriteLine();

        var films = terminal.Ask(
            $"Where do finished films go? (Enter: {ProjectPaths.DefaultFilms} at the root of the repository)",
            string.Empty);

        var retention = int.Parse(terminal.Ask(
            "How many days does the cache keep a spoken clip after its last use? (0 keeps everything)",
            CacheEntry.DefaultRetentionDays.ToString(CultureInfo.InvariantCulture),
            a => int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? null : "Type a whole number of days, 0 or more."),
            CultureInfo.InvariantCulture);

        return new InitOptions
        {
            Target = kind,
            Languages = languages,
            Voices = voices,
            MarkAiNarration = markAiNarration,
            Highlight = highlight,
            Scroll = scroll,
            Click = click,
            Width = width,
            Height = height,
            Films = films.Length == 0 ? null : films,
            RetentionDays = retention,
        };
    }

    /// <summary>What was chosen, one line per decision, before anything is written.</summary>
    public static void Summarise(InitOptions options, string target, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);

        var films = options.Target == FilmTarget.Web
            ? $"a web application, {(options.HasStart ? $"from {options.Start}" : "its address still to be set (\"url\" in cueline.json)")}"
            : $"a desktop application, {(options.HasStart ? options.Start : "its program still to be set (Launch in the story)")}";

        output.WriteLine("About to write:");
        output.WriteLine($"  project      {options.Name}  in {target}");
        output.WriteLine($"  films        {films}");
        output.WriteLine($"  tests        {options.Framework.DisplayName()}");
        SummariseDriver(options, output);
        SummariseSettings(options, output);
    }

    /// <summary>The line of the summary about the browser, for a web project; nothing for a desktop one.</summary>
    internal static void SummariseDriver(InitOptions options, TextWriter output)
    {
        if (options.Target == FilmTarget.Web)
            output.WriteLine($"  browser      {(options.Driver == BrowserDriver.Selenium ? "Selenium WebDriver (Chrome; Selenium Manager fetches the driver)" : "Playwright (Chromium: cueline install browsers)")}");
    }

    /// <summary>The lines of the summary about the films: voices, look, picture, where films go, the cache.</summary>
    internal static void SummariseSettings(InitOptions options, TextWriter output)
    {
        var click = options.Click switch
        {
            null => options.Target == FilmTarget.Web ? $"a ring, {ClickMark.Default.Css} (the default)" : "nothing (the default on a desktop)",
            { Mark: "none" } => "none",
            var c => $"a ring, {c.Color ?? ClickMark.Default.Css}",
        };

        output.WriteLine($"  voices       {string.Join(", ", options.Languages.Select(l => $"{l}: {options.Voices[l].Voice} ({options.Voices[l].Engine})"))}");

        if (options.MarkAiNarration is { } marked)
            output.WriteLine($"  AI mark      {(marked ? "the film says its narration is AI-generated" : "none")}");

        output.WriteLine($"  look         highlight {options.Highlight.ToString().ToLowerInvariant()}{(options.Target == FilmTarget.Web ? $", scroll {options.Scroll.Name()}" : string.Empty)}, click {click}");
        output.WriteLine($"  picture      {options.Width}x{options.Height}");
        output.WriteLine($"  films go to  {options.Films ?? ProjectPaths.DefaultFilms + " at the root of the repository"}");
        output.WriteLine($"  cache        {ProjectPaths.DefaultCache}, {(options.RetentionDays == 0 ? "everything kept" : $"kept {options.RetentionDays} day(s) after last use")}");

        var paid = options.Languages.Select(l => options.Voices[l].Engine).Where(e => e is not ("piper" or Cueline.Render.Speech.CloudEngines.Windows or Cueline.Render.Speech.CloudEngines.CuelineVoice)).Distinct(StringComparer.Ordinal).ToList();

        if (paid.Count > 0)
            output.WriteLine($"  note         {string.Join(", ", paid)} {(paid.Count == 1 ? "needs" : "need")} an account and a key; cueline doctor says what is missing");
    }

    /// <summary>
    /// Why a program would not start, or <c>null</c> when it looks like it would: a path that names
    /// no file, or a bare name that is not on the PATH.
    /// </summary>
    public static string? Missing(string program)
    {
        if (program.IndexOfAny(['/', '\\']) >= 0 || Path.IsPathRooted(program))
            return File.Exists(program) ? null : $"there is no file '{program}' on this machine.";

        return new RealMachine().Which(program) is null && !File.Exists(Path.Combine(Environment.SystemDirectory, program))
            ? $"'{program}' is not on the PATH of this machine."
            : null;
    }

    /// <summary>
    /// The languages in <paramref name="answer"/>, each in its canonical form (<c>pt_br</c> is <c>pt-BR</c>)
    /// and once, or <c>null</c> when there is none or one is not a language code.
    /// </summary>
    internal static string[]? Languages(string answer)
    {
        var typed = answer.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var languages = new List<string>(typed.Length);

        foreach (var code in typed)
        {
            if (!LanguageCode.TryNormalize(code, out var canonical))
                return null;

            if (!languages.Contains(canonical, StringComparer.Ordinal))
                languages.Add(canonical);
        }

        return languages.Count > 0 ? [.. languages] : null;
    }

    internal static (int Width, int Height)? Size(string answer)
    {
        var match = PictureSize().Match(answer);

        return match.Success
            && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            && width is >= 64 and <= 7680 && height is >= 64 and <= 4320
            && width % 2 == 0 && height % 2 == 0
                ? (width, height)
                : null;
    }

    [GeneratedRegex(@"^\s*(\d+)\s*[xX×*,]\s*(\d+)\s*$")]
    private static partial Regex PictureSize();
}
