using Cueline.Render.Speech;

namespace Cueline.Cli;

internal static partial class Templates
{
    public static string Ignore => """
        bin/
        obj/
        artifacts/

        """;

    /// <summary>Where the build puts the assembly <c>cueline render</c> is given.</summary>
    public static string Output(InitOptions options)
        => options.Target == FilmTarget.Desktop ? "bin/Debug/net10.0-windows" : "bin/Debug/net10.0";

    /// <summary>The project's README: how to make the first film, and what to change first.</summary>
    public static string ReadmeFor(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var page = PageFor(options)!.Value.File.Replace('\\', '/');
        var (what, start) = options.Target switch
        {
            FilmTarget.Web => ("the first screen of your application",
                "The story starts at `\"url\"` in `cueline.json`. Add a step for each thing a person does,\n" +
                "and a method on the page object for each of them."),
            _ => ("the main window of your application",
                "The story starts the program named in `Options.Launch`. Add a step for each thing a person\n" +
                "does, and a method on the window for each of them."),
        };

        var selenium = options is { Target: FilmTarget.Web, Driver: BrowserDriver.Selenium };
        var browser = selenium
            ? """

                The browser is the Chrome on this machine: Selenium starts it, headless, and Selenium Manager
                fetches the matching driver by itself on the first run. There is nothing to install for it.

                """
            : options.Target == FilmTarget.Web
            ? """

                The browser is a separate download: Playwright drives its own Chromium, not the Chrome or Edge
                you browse with, and each Playwright version needs its own build of it. After `dotnet build`:

                ```
                cueline install browsers
                ```

                """
            : string.Empty;

        return $$"""
            # __NAME__

            Narrated tutorials, made from {{(options.Target == FilmTarget.Desktop ? "desktop UI tests" : selenium ? "Selenium WebDriver tests" : "Playwright tests")}} by [Cueline](https://github.com/cueline/cueline).

            ```
            dotnet build
            cueline render {{Output(options)}}/__NAME__.dll how-to-get-started
            ```

            Out come `<story>-<language>.mp4`, its subtitles, `guide.md` and a still picture of every step, in every
            language this project ships, under `artifacts/films/<story>/<language>/`.

            ## What to change first

            | File | What it is |
            |---|---|
            | `Stories/HowToGetStarted.cs` | the steps, and what is said over each of them |
            | `{{page}}` | {{what}} |
            | `cueline.json` | languages, voices, the size of the picture — your editor suggests and explains every key |

            {{start}}

            ## Before the first film

            ```
            cueline doctor
            ```

            It says what is missing, and for each thing the command that fixes it. Cueline needs ffmpeg
            for the film, and a speech engine for the narration — Piper is free, offline and needs no
            account. ffmpeg installs with one command (winget on Windows, Homebrew on macOS), and Piper
            with the voices `cueline.json` names with another — downloaded and checked by SHA-256, no
            Python needed:

            ```
            cueline install ffmpeg
            cueline install piper
            ```
            {{browser}}
            A plain `dotnet test` records nothing and needs neither: it only checks that the story still
            plays.

            ## Where things live

            ```
            cueline.json          settings, and the mark of the project's root
            .cueline/
              scripts/            helper scripts, committed — e.g. a speech engine's wrapper
              assets/             boards, slides, logos the stories use, committed
              cache/              working files and spoken clips; never committed, pruned after
                                  "cache.retentionDays" without use
            ```

            Finished films go to `artifacts/films/<story>/<language>/` at the root of the repository.
            `"paths"` in `cueline.json` moves any of these.

            ## Voices

            These engines are built in — {{string.Join(", ", VoiceChoices.Engines.Select(e => $"`{e.Name}`"))}} — and are chosen by
            name in `"voices"`, with no script and nothing else in the file:

            ```json
            "voices": {
              "en": { "engine": "piper", "voice": "en_US-ljspeech-high" },
              "pl": { "engine": "azure", "voice": "pl-PL-AgnieszkaNeural", "rate": "-8%" }
            }
            ```

            A key never goes in `cueline.json`. Each has one name, read from the environment or from
            `dotnet user-secrets` (`dotnet user-secrets set <name> <value> --id cueline`):
            `{{Secret.AzureKey.Name}}` and `{{Secret.AzureRegion.Name}}` for azure,
            `{{Secret.ElevenLabsKey.Name}}` for elevenlabs, `{{Secret.GoogleKey.Name}}` for google,
            `{{Secret.OpenAiKey.Name}}` for openai.
            `cueline voices --lang pl` lists the voices; `cueline voices --sample pl` says one sentence.

            """;
    }

    /// <summary>
    /// What <c>.cueline/.gitignore</c> says: the cache is made again whenever it is needed, and is
    /// never committed. Kept in the folder itself so a project's own <c>.gitignore</c> stays its own.
    /// </summary>
    public static string CuelineIgnore => """
        # Made again whenever it is needed: working files, spoken clips, temporary files.
        cache/

        """;

    /// <summary>Holds an empty folder in a repository, which keeps folders only for the files in them.</summary>
    public static string Keep => string.Empty;
}
