using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// What <c>cueline</c> does with its arguments: which command they name, and the exit code it ends
/// with — 0 when it did what was asked (help included), 1 for usage and for a problem in the project (said as a
/// sentence), 2 for a fault in Cueline itself.
/// </summary>
internal static class CommandLine
{
    // Every name a command line may start with, the hidden one too.
    private static readonly string[] Commands =
    [
        "init", "render", "stories", "describe", "index", "mcp", "whats-new", "doctor", "install", "voices", "speak", "lexicon",
        "cut", "shoot", "poster", "scan", Installers.BrowserStart.Command, "--version", "-v",
    ];

    /// <summary>Runs the command <paramref name="args"/> name and returns the exit code.</summary>
    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            // Before anything is dispatched: someone asking how a command works must not have it run.
            if (AskedForHelp(args))
                return PrintHelp(args[0]);

            return args switch
            {
                // Many films, one after another, each with its own result: several stories, --all, or an
                // option only a queue has. With or without the assembly.
                ["render", .. var rest] when RenderQueue.Asked(rest) => await RenderQueue.RunAsync(rest),
                // A story in any language, played through "test.command" in cueline.json: no assembly, no SDK.
                ["render", "--story", var slug, .. var rest]
                    => FilmIndex.Renew(await RenderContract(slug, rest), rest, Directory.GetCurrentDirectory()),
                ["render", var slug, .. var rest] when !slug.StartsWith('-') && !Arguments.IsAssembly(slug)
                    => FilmIndex.Renew(await RenderContract(slug, rest), rest, Directory.GetCurrentDirectory()),
                ["stories"] => await Stories.RunContractAsync(Directory.GetCurrentDirectory()),
                ["stories", "--json"] => await JsonOutput.ToStandardAsync(json => Stories.RunContractJsonAsync(Directory.GetCurrentDirectory(), json)),
                ["render", var assembly, var slug, .. var rest]
                    => FilmIndex.Renew(
                        await Cueline.Cli.Commands.Render.RunAsync(assembly, slug, RenderOptions.Parse(rest)), rest, Path.GetDirectoryName(Path.GetFullPath(assembly))!),
                ["init", .. var rest] => Init.Start(
                    Arguments.Positional(rest, "--highlight", "--scroll", "--framework", "--target", "--start", "--languages",
                        "--project", "--driver", "--engine", "--voice", "--click", "--size", "--films", "--retention"),
                    Arguments.Option(rest, "--highlight"), Arguments.Option(rest, "--scroll"), Arguments.Option(rest, "--framework"),
                    rest.Contains("--yes") || rest.Contains("-y"), Launcher.System,
                    Arguments.Option(rest, "--target"), Arguments.Option(rest, "--start"), Arguments.Option(rest, "--languages"),
                    new InitFlags
                    {
                        Project = Arguments.Option(rest, "--project"),
                        Driver = Arguments.Option(rest, "--driver"),
                        Engine = Arguments.Option(rest, "--engine"),
                        Voices = Arguments.Options(rest, "--voice"),
                        Click = Arguments.Option(rest, "--click"),
                        Size = Arguments.Option(rest, "--size"),
                        Films = Arguments.Option(rest, "--films"),
                        Retention = Arguments.Option(rest, "--retention"),
                        Example = rest.Contains("--no-example") ? false : null,
                        Switch = rest.Contains("--no-switch") ? false : null,
                        DryRun = rest.Contains("--dry-run"),
                    }),
                ["install", var what, .. var rest] => await Install.RunAsync(what, rest),
                ["stories", var assembly] => Stories.Run(assembly),
                ["stories", var assembly, "--json"] => JsonOutput.ToStandard(json => Stories.RunJson(assembly, json)),
                ["mcp", .. var rest] => await Cueline.Cli.Mcp.CuelineServer.RunAsync(rest),
                ["voices", .. var rest] => await Voices.RunAsync(rest),
                ["speak", "--sample", ..] => await Voices.RunAsync(args[1..]),
                ["lexicon", .. var rest] => await LexiconTool.RunAsync(rest, Console.Out),
                ["speak", var assembly, var slug] => await Speak.RunAsync(assembly, slug),
                ["cut", var assembly, var slug, .. var rest]
                    => FilmIndex.Renew(
                        await Cut.RunAsync(
                            assembly, slug, Arguments.Language(rest, "--lang"), Arguments.Options(rest, "--export"), Arguments.Option(rest, "--formats"), Arguments.Option(rest, "--variant"),
                            rest.Contains("--strict")),
                        rest,
                        Path.GetDirectoryName(Path.GetFullPath(assembly))!),
                ["describe", .. var rest] => await Describe.RunAsync(rest),
                ["index", .. var rest] => await FilmIndex.RunAsync(rest),
                ["whats-new", var assembly, var version, .. var rest]
                    when !version.StartsWith('-')
                    => await WhatsNew.RunAsync(assembly, version, Arguments.Language(rest, "--lang"), rest.Contains("--render")),
                // A project played through "test.command": the tests describe what is new.
                ["whats-new", var version, .. var rest] when !version.StartsWith('-') && !Arguments.IsAssembly(version)
                    => await WhatsNew.RunContractAsync(Directory.GetCurrentDirectory(), version, Arguments.Language(rest, "--lang"), rest.Contains("--render")),
                ["shoot", var page, var output, .. var rest] => await Shoot.RunAsync(page, output, rest),
                ["poster", var film, .. var rest] => await Poster.RunAsync(film, Arguments.Option(rest, "--at")),
                ["scan", var film, .. var rest] when !film.StartsWith('-') => await Scan.RunAsync(film, Arguments.Language(rest, "--lang")),
                ["doctor", .. var rest] => await Doctor.RunAsync(fix: rest.Contains("--fix")),
                // Doctor's own, not for people: see BrowserStart.
                [Installers.BrowserStart.Command, var engine, var folder] => await Installers.BrowserStart.RunAsync(engine, folder),
                ["--version"] or ["-v"] => Version(),
                [var name, ..] when !Commands.Contains(name, StringComparer.Ordinal) => Unknown(name),
                _ => Usage(),
            };
        }
        catch (Exception ex) when (ex is CuelineException or RenderException or Cueline.Artifacts.ProjectConfigException)
        {
            // A problem in the project or in cueline.json, not a crash. It says what to do about it, so it
            // is printed as a sentence rather than as a stack trace nobody reads.
            Console.Error.WriteLine($"cueline: {ex.Message}");

            // The cause, when there is one: "the story failed while being read" alone does not say which line.
            for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
                Console.Error.WriteLine($"  because {inner.GetType().Name}: {inner.Message}");

            return 1;
        }
        catch (Exception ex)
        {
            // Anything reaching here is a fault in Cueline rather than in the project. Said plainly, with
            // the detail kept underneath: a bare stack trace is the wrong answer from a command-line tool,
            // and silence would be worse.
            Console.Error.WriteLine(
                $"cueline: something went wrong inside Cueline itself — {ex.GetType().Name}: {ex.Message}");
            Console.Error.WriteLine("This is a bug. Please report it with the detail below.");
            Console.Error.WriteLine();
            Console.Error.WriteLine(ex);

            return 2;
        }
    }

    private static Task<int> RenderContract(string slug, string[] rest)
    {
        var o = RenderOptions.Parse(rest);

        return Cueline.Cli.Commands.Render.RunContractAsync(
            Directory.GetCurrentDirectory(), slug, o.Language, o.Silent, o.Measure, o.FramesOnly, o.Flavours, o.Isolated, o.Formats, o.Variant, o.Strict);
    }

    private static int Version()
    {
        Console.WriteLine(PackageVersion.Current);

        return 0;
    }

    private static int Usage()
    {
        Console.WriteLine(Help);

        return 1;
    }

    private static int Unknown(string name)
    {
        Console.Error.WriteLine($"cueline: unknown command '{name}'");

        return Usage();
    }

    // A sentence to say ("--text", "lexicon show") may itself be "-h".
    private static bool AskedForHelp(string[] args)
    {
        if (args is ["--help" or "-h", ..])
            return true;

        if (args.Length == 0 || !Commands.Contains(args[0], StringComparer.Ordinal))
            return false;

        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] is "--help" or "-h" && args[i - 1] != "--text" && !(i == 2 && args is ["lexicon", "show", ..]))
                return true;
        }

        return false;
    }

    // The command's own lines of the help; all of it for install and for a name it has none for.
    private static int PrintHelp(string command)
    {
        var lines = Help.ReplaceLineEndings("\n").Split('\n');
        var own = new List<string>();
        var taking = false;

        foreach (var line in lines)
        {
            if (line.StartsWith("  cueline ", StringComparison.Ordinal))
                taking = line["  cueline ".Length..].Split(' ')[0] == command;
            else if (!line.StartsWith("     ", StringComparison.Ordinal))
                taking = false;

            if (taking)
                own.Add(line);
        }

        // The options listed apart are render's and cut's.
        if (command is "render" or "cut")
            own.AddRange(lines.SkipWhile(line => line != "Options").Prepend(string.Empty));

        Console.WriteLine(command == "install" || own.Count == 0 ? Help : string.Join(Environment.NewLine, own));

        return 0;
    }

    /// <summary>What <c>cueline</c> prints with no command, or one it does not know.</summary>
    internal static string Help => $"""
            cueline — turn UI tests (Playwright, Selenium, Windows desktop) into narrated tutorials

              cueline init    [folder]                start a project with a first story to fill in; at a keyboard
                                                      it asks a few questions, each with a suggestion
                              [--highlight dim|outline|none]  how a step's target is shown
                              [--scroll when-needed|center]   when the page travels to it
                              [--framework xunit|nunit|mstest] the test framework; xunit when left out
                              [--target web|desktop]  what it films; web when left out
                              [--driver playwright|selenium]  what drives the browser; playwright when
                                                      left out; selenium takes any framework (Cueline.Selenium.<framework>)
                              [--start <url|program>] where the story starts: your application's address or program
                              [--languages en,pl]     the languages, each read by piper until you choose
                              [--engine <name>]       who reads them: {VoiceChoices.EngineNames()}
                              [--voice [lang=][engine:]voice]  one language's voice (repeat for each)
                              [--click ripple|none|#rrggbb]    what a click leaves on the screen
                              [--size 1280x800]       the picture, and so the film
                              [--films <folder>]      where finished films go; artifacts/films when left out
                              [--retention <days>]    how long the cache keeps what it has not used
                              [--dry-run]             say what would be written, and write nothing
                              [--yes] [-y]            ask nothing: write the defaults and the flags given
              cueline init    [--project <csproj>]    in a folder with a test project (xUnit, NUnit, MSTest),
                                                      add Cueline to it instead: packages, cueline.json,
                                                      .cueline/ and an example story; it asks only about
                                                      the films, and takes the flags above, plus
                              [--no-example]          ... no example story in Films/
                              [--no-switch]           ... never switch the test framework's packages (xUnit
                                                      v2 to v3, say); without it the switch is shown and made
              cueline render  <assembly> <slug>       make the film: say it, record it, cut it
                              [--frames-only]         only the written guide: each step photographed in the
                                                      browser, no narration, no film — quick, and free
                              [--export <site>]       the guide for a documentation site too, beside guide.md:
                                                      mkdocs, docusaurus or docfx (a list, or repeated)
                              [--isolated]            record inside Windows Sandbox: nothing of yours in the
                                                      frame, your mouse stays yours; narration and cut stay here
                              [--variant <name>]      cut a variant of the film ("variants" in cueline.json) from
                                                      the recording there is — recorded only when there is none;
                                                      only the variant is made, as <film>-<name>.mp4
                              [--renew-index]         write the index of films afterwards, even when cueline.json
                                                      has no "index" (with it, every render writes it anyway)
                              [--strict]              fail a film that does not run smoothly (frames repeated on
                                                      a beat, or a picture frozen in the middle of motion)
                                                      instead of keeping it with a WARNING
              cueline render  <assembly> <slug>...    many films, one after another, each with its own
                              [--all]                 result: the stories named, or --all for every one (by
                                                      line, then Order, then slug), with the options above
                                                      for every film, and
                              [--timeout <minutes>]   ... how long one film may take; its test run is ended
                              [--stop-on-error]       ... start no further film once one fails
                                                      A file named STOP in .cueline/cache stops the queue
                                                      after the film being made. The summary goes to the
                                                      console and .cueline/cache/queue.json; exit code 1
                                                      when any film failed. --isolated records them all in
                                                      one Windows Sandbox
              cueline render  <slug>... | --all       the same for stories in any language: played through
                              [--story <slug>]        "test.command" in cueline.json, which writes the files
                                                      of docs/contract — no assembly and no .NET SDK needed
              cueline stories <assembly>              list the stories in a built test assembly
                              [--json]                ... as JSON, for a program
              cueline stories                         ... or the ones "test.command" lists (stories.json)
                              [--json]                ... each described by its tests, as JSON
              cueline describe [<assembly>]           every film: where its files are, what it says and the
                              [--json]                settings it is made with; --json for a program
                              [--story s] [--lang l]  ... only one story, or one language
              cueline index                           write the page that lists every film: one HTML file with
                                                      a tab per line, the films, their materials and a search
                                                      down to the sentence ("index" in cueline.json; with it,
                                                      every render and cut writes the page again)
              cueline mcp                             serve this project to an AI agent (Model Context Protocol,
                              [--project <folder>]    over stdio): read stories, render, read the guide and why a
                              [--assembly <dll>]      step failed. It writes no files; the agent's edits are reviewed.
                                                      A project with "test.command" (TypeScript) needs no assembly
                              [--beginner]            for a person who does not program: may start where there is
                                                      no project yet, and adds tools that make the project, set its
                                                      look, connect a voice (the key typed in a local window, never
                                                      in the chat) and open the finished film
              cueline whats-new <assembly> <version>  one film of everything marked as new in a release
                              [--render]              render those stories first; otherwise their films
                                                      have to exist already
                              [--lang <code>]         one language instead of every one
              cueline whats-new <version>             ... the same for a project played through "test.command"
              cueline doctor                          check what this machine is missing, and say the
                              [--fix]                 command for each; --fix runs the installers, after asking
              cueline install ffmpeg                  install ffmpeg (winget on Windows, Homebrew on macOS)
              cueline install browsers                download the Chromium build the project's Playwright drives
                                                      (in an npm project: npx playwright install chromium;
                                                      a Selenium project needs none: Selenium Manager)
              cueline install piper                   download Piper and the voices the project reads: the
                                                      free voice, no account, no Python; checked by SHA-256
                              [--voice <name>]        ... one voice instead, e.g. pl_PL-gosia-medium
                              [--list [lang]]         ... list Piper's voices; + installed, * suggested
                              [--dry-run]             say what would be run, and run nothing
                              [--yes] [-y]            piper: you agree to the publisher, licence, size
                                                      and restrictions it names, so it does not ask
              cueline install cueline-voice           download, install and start Cueline Voice (Windows, asks first)
                                                      (or: cueline install voice)
                              [--dry-run]             say what would be done, and do nothing
                              [--yes] [-y]            agree to each download, so it does not ask
              cueline voices  [--lang <code>]         list the voices of each language's engine
                              [--engine <name>]       ... or of one engine: {VoiceChoices.EngineNames()}
              cueline voices  --sample <code>         say one sentence in the language's voice; prints the file
                              [--engine e --voice v]  ... or in a voice not in cueline.json yet
                              [--rate -8%] [--play]   ... at another pace; open it in the audio player
                              [--text "..."]          ... saying this, through the lexicon, as a film would
              cueline lexicon show "<text>"           what the narrator is sent for a sentence: SSML or text
                              [--lang l] [--engine e --voice v]
              cueline lexicon check <assembly> [slug] words in the stories that will likely sound wrong
              cueline lexicon check [slug]            ... in a project played through "test.command"
              cueline lexicon pls --lang <code>       the lexicon as a PLS file, for a service's own dictionary
                              [--out file.pls]

            The three parts of render, for when one of them is all you need

              cueline speak   <assembly> <slug>       say the story, before anything is recorded
              cueline cut     <assembly> <slug>       cut the film from the recording and the narration
                              [--export <site>]       ... and export its guide, as render does
                              [--variant <name>]      ... a variant of it, from the same recording
                              [--strict]              ... failing a film that does not run smoothly, as render does
              cueline shoot   <page.html> <out.png>   photograph a page — for a watermark or a title card
                              [--width n] [--height n] [--select css] [--transparent]
              cueline poster  <video.mp4>             give a finished film its cover, without recording
                              [--at seconds]          which frame; "look.poster.at" when left out

            Before publishing

              cueline scan    <film.mp4 | slug>       read the finished film for secrets with OCR (Windows):
                              [--lang <code>]         e-mail addresses, tokens, passwords, card numbers;
                                                      exits 1 when it finds one

            Options
              --lang <code>                           one language instead of every one
              --silent                                skip the narration: film, page and pictures only
              --no-measure                            do not time the actions first (the film is quicker
                                                      to make and each step acts before its sentence)
              --formats vertical,square               render and cut: also a vertical (1080x1920) and/or a
                                                      square (1080x1080) version with a camera that follows
                                                      the action and subtitles burned in; "none" for none.
                                                      Overrides "encoding.formats" in cueline.json
            """;
}
