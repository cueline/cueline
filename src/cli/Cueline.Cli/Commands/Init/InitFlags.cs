using System.Globalization;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// What <c>cueline init</c> is told on the command line beyond the folder and the look, framework,
/// target, start and languages: one flag for each question it asks, so a script — CI, or the one a
/// tutorial film is made from — gets exactly what a person at the keyboard would, without a keyboard.
/// </summary>
internal sealed record InitFlags
{
    /// <summary><c>--project</c>: the test project to add Cueline to, when the folder has several.</summary>
    public string? Project { get; init; }

    /// <summary><c>--driver</c>: what drives the browser — playwright or selenium.</summary>
    public string? Driver { get; init; }

    /// <summary><c>--engine</c>: who reads every language — one of <see cref="VoiceChoices.Engines"/>.</summary>
    public string? Engine { get; init; }

    /// <summary><c>--voice</c>, once per language: <c>[language=][engine:]voice</c>.</summary>
    public IReadOnlyList<string> Voices { get; init; } = [];

    /// <summary><c>--click</c>: <c>ripple</c>, <c>none</c>, or a ring's colour as <c>#rrggbb</c>.</summary>
    public string? Click { get; init; }

    /// <summary><c>--size</c>: the picture, as <c>1280x800</c>.</summary>
    public string? Size { get; init; }

    /// <summary><c>--films</c>: where finished films go.</summary>
    public string? Films { get; init; }

    /// <summary><c>--retention</c>: how many days the cache keeps what it has not used.</summary>
    public string? Retention { get; init; }

    /// <summary><c>--example</c> or <c>--no-example</c>: whether an example story is added to an existing project.</summary>
    public bool? Example { get; init; }

    /// <summary><c>--switch</c> or <c>--no-switch</c>: whether an incompatible test framework version may be switched.</summary>
    public bool? Switch { get; init; }

    /// <summary><c>--dry-run</c>: say what would change, and change nothing.</summary>
    public bool DryRun { get; init; }

    /// <summary>Whether any of these answers one of the questions, so that none is asked.</summary>
    public bool AnswersAQuestion
        => Driver is not null || Engine is not null || Voices.Count > 0 || Click is not null || Size is not null
            || Films is not null || Retention is not null || Example is not null || Switch is not null;

    /// <summary>
    /// The options with these flags laid over them. Checked here, before anything is written, so a
    /// typo costs a retyped command and not a half-changed project.
    /// </summary>
    public InitOptions ApplyTo(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (Driver is not null)
            options = options with { Driver = Drivers.Parse(Driver) };

        var voices = new Dictionary<string, VoiceEntry>(options.Voices, StringComparer.Ordinal);

        if (Engine is not null)
        {
            var engine = EngineNamed(Engine);

            foreach (var language in options.Languages)
                voices[language] = new VoiceEntry(engine, Init.SuggestedVoice(engine, language));
        }

        foreach (var spec in Voices)
        {
            var (language, engine, voice) = VoiceSpec(spec, options.Languages, voices);

            voices[language] = new VoiceEntry(engine, voice);
        }

        options = options with { Voices = voices };

        if (Click is not null)
            options = options with { Click = ClickNamed(Click, options.Target) };

        if (Size is not null)
        {
            var (width, height) = InitWizard.Size(Size)
                ?? throw new CuelineException($"--size {Size} is not a picture size. Give it as width x height, e.g. 1280x800 or 1920x1080.");

            options = options with { Width = width, Height = height };
        }

        if (Films is not null)
            options = options with { Films = Films.Trim().Length == 0 ? null : Films.Trim() };

        if (Retention is not null)
        {
            if (!int.TryParse(Retention, NumberStyles.None, CultureInfo.InvariantCulture, out var days))
                throw new CuelineException($"--retention {Retention} is not a number of days. Give a whole number, 0 or more; 0 keeps everything.");

            options = options with { RetentionDays = days };
        }

        return options;
    }

    private static string EngineNamed(string name)
    {
        var engine = name.Trim().ToLowerInvariant();

        return VoiceChoices.Engines.Any(e => e.Name == engine)
            ? engine
            : throw new CuelineException($"'{name}' is not a speech engine Cueline knows. Use one of: {string.Join(", ", VoiceChoices.Engines.Select(e => e.Name))}.");
    }

    private static (string Language, string Engine, string Voice) VoiceSpec(
        string spec, IReadOnlyList<string> languages, Dictionary<string, VoiceEntry> voices)
    {
        var text = spec.Trim();
        string language;

        if (text.IndexOf('=', StringComparison.Ordinal) is var equals and >= 0)
        {
            var named = LanguageCode.TryNormalize(text[..equals].Trim(), out var canonical) ? canonical : null;

            language = languages.FirstOrDefault(l => string.Equals(l, named, StringComparison.Ordinal))
                ?? throw new CuelineException($"--voice {spec} names '{text[..equals].Trim()}', which is not one of the languages ({string.Join(", ", languages)}).");
            text = text[(equals + 1)..].Trim();
        }
        else if (languages.Count == 1)
        {
            language = languages[0];
        }
        else
        {
            throw new CuelineException($"--voice {spec} does not say which language it reads. Give it as --voice <language>=<voice>, e.g. --voice {languages[0]}={text}.");
        }

        var engine = voices[language].Engine;

        if (text.IndexOf(':', StringComparison.Ordinal) is var colon and >= 0)
        {
            engine = EngineNamed(text[..colon]);
            text = text[(colon + 1)..].Trim();
        }

        return text.Length > 0
            ? (language, engine, text)
            : throw new CuelineException($"--voice {spec} names no voice. `cueline voices --lang {language}` lists them.");
    }

    private static ClickEntry? ClickNamed(string click, FilmTarget target) => click.Trim().ToLowerInvariant() switch
    {
        "none" => new ClickEntry { Mark = "none" },

        // A browser run draws the default ring without being told, as the wizard leaves it out too.
        "ripple" => target == FilmTarget.Web ? null : new ClickEntry { Mark = "ripple" },
        var colour when HexColor.IsWritten(colour) => new ClickEntry { Mark = "ripple", Color = colour },
        _ => throw new CuelineException($"--click {click} is not a click mark. Use ripple, none, or a ring's colour as #rrggbb."),
    };
}
