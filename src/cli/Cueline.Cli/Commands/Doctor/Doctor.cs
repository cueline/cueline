using Cueline.Artifacts;
using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Cli.Commands;

/// <summary>
/// Says what this machine is missing, before anything expensive happens — and where the project
/// keeps what it makes.
/// <para>
/// Speech is made first and recording second, so a machine that cannot record still gets as far as
/// paying for narration. One command up front is cheaper than finding out after the invoice.
/// </para>
/// <para>
/// Every problem comes with the exact command that fixes it. "ffmpeg MISSING" sends people to a search
/// engine; "run: cueline install ffmpeg" does not. With <c>--fix</c>, the ones Cueline can install
/// itself are installed — after asking, and only when there is somebody to ask.
/// </para>
/// </summary>
internal static partial class Doctor
{
    /// <summary>The command that installs ffmpeg, as doctor names it.</summary>
    public const string InstallFfmpeg = "cueline install ffmpeg";

    /// <summary>The command that installs the project's browser, as doctor names it.</summary>
    public const string InstallBrowsers = "cueline install browsers";

    /// <summary>What to do when a sandbox may be in the way: of a browser that does not start, or of a refused read.</summary>
    public const string SandboxHint =
        "If you run inside an AI assistant's sandbox, it may be blocking this: ask the owner for permission to run cueline outside it.";

    /// <summary>What a check says when the machine refused to be read.</summary>
    public const string ReadBlocked = "WARNING — unknown: reading Windows settings was blocked";

    /// <summary>What to do about it: the same advice, said once however many checks were refused.</summary>
    public const string BlockedHint = SandboxHint;

    /// <summary>The margin every fix is written at, under the line it fixes.</summary>
    private const string FixIndent = "                 ";

    private const string OpenANewTerminal =
        "open a new terminal, so it gets the PATH the installer set, and run cueline doctor again";

    /// <inheritdoc cref="Doctor"/>
    public static Task<int> RunAsync(bool fix = false)
        => RunAsync(Directory.GetCurrentDirectory(), Terminal.System, new RealMachine(), fix);

    /// <summary>
    /// Looks at the project found by walking up from <paramref name="from"/>, the way every other
    /// command finds it, and writes what it found to <paramref name="output"/>.
    /// </summary>
    public static Task<int> RunAsync(string from, TextWriter output)
        => RunAsync(from, new Terminal(TextReader.Null, output, interactive: false), new RealMachine(), fix: false);

    /// <summary>
    /// The whole check, on <paramref name="machine"/>. With <paramref name="fix"/>, offers to run each
    /// installer a failed check names — on an interactive <paramref name="terminal"/> only.
    /// </summary>
    public static async Task<int> RunAsync(string from, Terminal terminal, IMachine machine, bool fix)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(machine);

        // Started by npx (npm's @cueline/cli), the commands it names are the ones typed after npx.
        terminal = Launcher.For(terminal, machine.Environment(Launcher.Variable));

        var output = terminal.Out;
        var found = ProjectRoot.Find(from);
        var root = found ?? Path.GetFullPath(from);
        var project = ProjectConfig.Load(root);
        var render = project.ForRendering(root);
        var fixes = new List<DoctorFix>();

        output.WriteLine($"configuration    {(found is null ? "none found — using defaults" : Path.Combine(found, ProjectConfig.FileName))}");

        if (found is not null)
            CheckConfiguration(found, project, output, fixes);

        await CheckVoicesAsync(render, root, machine, output, fixes);

        var spoken = render.Languages.FirstOrDefault(l => l.Primary is "pl" or "en", render.Languages.FirstOrDefault(Language.Parse("en")));

        output.WriteLine($"best free voice here: {(await VoiceAdvisor.AdviseAsync(machine, spoken)).Reason}");
        await CheckFfmpegAsync(project, machine, output, fixes);
        await CheckBrowserAsync(found, project, machine, output, fixes);

        fixes.AddRange(Fonts(project.Requires.Fonts, machine, output, out var blocked));

        foreach (var line in BrandFonts(project.Brand, project.Requires.Fonts))
            output.WriteLine(line);

        foreach (var line in Folders(ProjectPaths.For(root, project), project.Cache))
            output.WriteLine(line);

        blocked |= await CheckDesktopAsync(found, project, machine, output, fixes);

        // A warning and not a fix: nothing is known to be missing, so the exit code stays as it was.
        // A browser that did not start has already put the same advice in the list of things to sort out.
        if (blocked && !fixes.Any(f => f.Command == BlockedHint))
            output.WriteLine($"\nWARNING — {BlockedHint}");

        return await ReportAsync(fixes, terminal, fix);
    }

    /// <summary>The settings in <c>cueline.json</c> and the declarations stories are checked against.</summary>
    private static void CheckConfiguration(string found, ProjectConfig project, TextWriter output, List<DoctorFix> fixes)
    {
        foreach (var line in UnknownSettings(File.ReadAllText(Path.Combine(found, ProjectConfig.FileName))))
            output.WriteLine(line);

        foreach (var problem in ConfigProblems(found))
        {
            output.WriteLine($"setting          PROBLEM — {problem}");
            fixes.Add(Fix(output, FixConfig));
        }

        // The stories themselves are checked by the build (the analyzer) and by cueline stories;
        // what doctor can check without them is the declarations they are checked against.
        var declarations = StoryProblems.Declarations(project);

        foreach (var problem in declarations)
            output.WriteLine($"meta             {problem}");

        if (declarations.Count > 0)
            fixes.Add(Fix(output, "correct \"meta\" in cueline.json; cueline stories then checks every story against it"));
    }

    /// <summary>Who reads each language, and whether that voice's engine or key is there.</summary>
    private static async Task CheckVoicesAsync(RenderConfig render, string root, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        output.WriteLine($"languages        {string.Join(", ", render.Languages)}");

        foreach (var language in render.Languages)
        {
            if (!render.Voices.TryGetValue(language, out var voice))
            {
                output.WriteLine($"voice {language,-10} MISSING — nobody reads this language");
                fixes.Add(Fix(output, $"add \"{language}\": {{ \"engine\": \"piper\", \"voice\": \"...\" }} to \"voices\" in cueline.json"));
                continue;
            }

            output.WriteLine($"voice {language,-10} {voice.Voice} ({voice.Engine})");

            if (voice.Engine == CloudEngines.Windows && CloudEngines.IsBuiltIn(voice.Engine, render))
            {
                await WindowsVoiceAsync(voice.Voice, machine, output, fixes);
                continue;
            }

            if (voice.Engine == CloudEngines.CuelineVoice && CloudEngines.IsBuiltIn(voice.Engine, render))
            {
                var problem = await machine.CuelineVoiceProblemAsync();

                if (problem is not null && CuelineVoiceStopped(problem, machine))
                {
                    // Not a fix: it is there, and clips already cached need no running program.
                    output.WriteLine($"{voice.Engine,-16} WARNING — installed, not running: {CuelineVoiceEngine.StartIt}");
                }
                else if (problem is not null)
                {
                    output.WriteLine($"{voice.Engine,-16} MISSING — {problem}");
                    fixes.Add(Fix(output, $"{CuelineVoiceEngine.StartIt} (to get the program: cueline install cueline-voice)"));
                }
                else
                {
                    output.WriteLine($"{voice.Engine,-16} running");
                }

                continue;
            }

            if (CloudEngines.IsBuiltIn(voice.Engine, render))
            {
                // A service over HTTPS: nothing to find on the PATH, only a key to find. A missing key
                // is a warning, not a problem: every clip may already be cached, and then none is
                // needed. So it is no fix either — the message itself says where the key goes.
                var missing = CloudEngines.MissingCredential(voice.Engine, new SpeechSecrets(render.SecretsId));

                output.WriteLine(missing is null
                    ? $"{voice.Engine,-16} key found"
                    : $"{voice.Engine,-16} WARNING — {missing} (not needed for clips already cached)");

                continue;
            }

            if (!render.Engines.TryGetValue(voice.Engine, out var engine))
            {
                output.WriteLine($"engine {voice.Engine,-9} MISSING — no such engine is defined");
                fixes.Add(Fix(output, $"define \"{voice.Engine}\" under \"engines\" in cueline.json"));
                continue;
            }

            if (engine.FindsInstalledPiper)
            {
                fixes.AddRange(await PiperAsync(voice.Voice, render, root, machine, output));
                continue;
            }

            if (!await FoundAsync(engine.Command, $"speaks with '{voice.Engine}'", machine, output))
                fixes.Add(Fix(output, EngineHint(voice.Engine, engine.Command)));
        }
    }

    /// <summary>ffprobe and ffmpeg, and libass when the project asks for the vertical or square versions.</summary>
    private static async Task CheckFfmpegAsync(ProjectConfig project, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        foreach (var (program, what) in new[] { (FfmpegCommands.Ffprobe, "measures how long each sentence lasts"), (FfmpegCommands.Ffmpeg, "cuts the film together") })
        {
            if (await FoundAsync(program, what, machine, output))
                continue;

            if (FfmpegFix(program, machine, output, fixes) is { } ffmpeg)
                fixes.Add(ffmpeg);
        }

        // Only for a project that asks for the vertical or square versions: nothing else burns subtitles.
        if (project.Encoding.Formats.Length > 0 && await machine.StartsAsync(FfmpegCommands.Ffmpeg))
        {
            // A misspelt name is said here too, rather than only when a render reaches it.
            SocialFormat.Parse(project.Encoding.Formats, "\"encoding.formats\" in cueline.json");

            if (await SocialCut.CanBurnSubtitlesAsync())
            {
                output.WriteLine("libass           found  (burns the subtitles into the vertical and square versions)");
            }
            else
            {
                output.WriteLine($"libass           MISSING — {SocialCut.MissingLibass}");
                fixes.Add(Fix(output, "replace ffmpeg with a build that has libass, or take \"formats\" out of \"encoding\" in cueline.json"));
            }
        }
    }

    /// <summary>The browser the stories play in: Playwright's, a Playwright Test project's, or Selenium's.</summary>
    private static async Task CheckBrowserAsync(string? found, ProjectConfig project, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        // A Playwright Test project has its Playwright in node_modules, not in a .NET build.
        if (found is not null && NodeProject.FindIn(found) is { UsesPlaywrightTest: true } node)
            fixes.AddRange(await NodeAsync(node, project, machine, output));
        else if (found is not null && Browsers.IsSelenium(found))
        {
            output.WriteLine(SeleniumBrowser(machine));

            if (Browsers.FindChrome(machine) is null)
                return;

            var build = Browsers.Builds(found).FirstOrDefault(b => File.Exists(Path.Combine(b, "Cueline.Selenium.dll")));

            if (build is null)
                output.WriteLine("browser start    not checked — no Cueline.Selenium in the project's build yet (run dotnet build)");
            else
                await StartAsync(BrowserEngine.Selenium, build, machine, output, fixes);
        }
        else if (Browser(found, machine, output) is { } browser)
        {
            fixes.Add(browser);
        }
        else if (found is not null
            && Browsers.FindInProject(machine, found) is { } driver
            && File.Exists(Path.Combine(driver.Folder, "Cueline.Playwright.dll")))
        {
            await StartAsync(BrowserEngine.Playwright, driver.Folder, machine, output, fixes);
        }
    }

    /// <summary>Starts the browser whose files were just found, since files alone do not say it runs.</summary>
    private static async Task StartAsync(BrowserEngine engine, string folder, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        if (await machine.StartBrowserAsync(engine, folder) is not { } error)
        {
            output.WriteLine("browser start    OK — started and closed again");

            return;
        }

        // A warning, not a failure: the first run downloads the driver, and that may take longer than the check waits.
        if (engine == BrowserEngine.Selenium && (error == BrowserStart.TimedOut(engine) || error == BrowserStart.Unread(engine)))
        {
            output.WriteLine("browser start    WARNING — could not finish in time (first driver download?)");

            return;
        }

        output.WriteLine($"browser start    FAILED — {error}");
        fixes.Add(new DoctorFix(SandboxHint, null, null));
    }

    /// <summary>The desktop a story is recorded on, the OCR that scans it for secrets, and Windows Sandbox.</summary>
    /// <returns>Whether any of it could not be read.</returns>
    private static async Task<bool> CheckDesktopAsync(string? found, ProjectConfig project, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        var desktop = machine.Desktop();

        foreach (var line in BeforeDesktopRecording(desktop, project.Capture.RecordedWidth, project.Capture.RecordedHeight))
            output.WriteLine(line);

        if (desktop is not null)
        {
            var isolatedHere = string.Equals(project.Isolation, SandboxEntry.IsolationSandbox, StringComparison.OrdinalIgnoreCase);
            var (line, problem) = DisplayScale(desktop, found is not null && FilmsDesktop(found), isolatedHere);

            output.WriteLine(line);

            // Counted among the things to sort out — and so doctor's exit code — only when the project
            // makes it a blocker: otherwise a render goes ahead with a warning, as it always did.
            if (problem && project.Desktop.RequireScale100)
                fixes.Add(Fix(output, FixScale));
            else if (problem)
                output.WriteLine($"{FixIndent}run: {FixScale}");
        }

        output.WriteLine(Ocr(machine.Os, machine.OcrLanguages(), project.Encoding.SecretScan.Mode));

        var sandbox = await machine.SandboxAsync();

        foreach (var line in BeforeIsolatedRecording(sandbox, project.Isolation))
            output.WriteLine(line);

        return sandbox is { EditionBlocked: true }
            || desktop is { DoNotDisturbBlocked: true } or { NotificationsBlocked: true } or { ProgramsBlocked: true } or { GameBarBlocked: true };
    }

    /// <summary>Lists what is left to sort out and, with <paramref name="fix"/>, offers to run each installer.</summary>
    private static async Task<int> ReportAsync(IEnumerable<DoctorFix> found, Terminal terminal, bool fix)
    {
        var output = terminal.Out;

        // Three languages read by one missing piper are one thing to sort out, not three.
        var fixes = found.DistinctBy(f => f.Command, StringComparer.Ordinal).ToList();

        if (fixes.Count == 0)
        {
            output.WriteLine("\nNothing missing.");

            return 0;
        }

        output.WriteLine($"\n{fixes.Count} thing(s) to sort out before a film will come out:");

        foreach (var each in fixes)
            output.WriteLine($"  {each.Command}");

        if (!fix)
        {
            if (fixes.Any(f => f.Run is not null))
                output.WriteLine("\n'cueline doctor --fix' runs the cueline install commands for you, after asking.");

            return 1;
        }

        return await FixAsync(fixes, terminal) ? 0 : 1;
    }

    /// <summary>Says what to do about one failed check, under it, and remembers it for the summary.</summary>
    private static DoctorFix Fix(TextWriter output, string command, Func<Task<int>>? run = null, string? asks = null)
    {
        output.WriteLine($"{FixIndent}run: {command}");

        return new DoctorFix(command, run, asks);
    }

    /// <summary>
    /// Runs the installers the failed checks named, each after a yes. Without a person to say yes,
    /// nothing is installed: a build that quietly installs software on the machine it runs on is
    /// worse than one that stops and says what is missing.
    /// </summary>
    private static async Task<bool> FixAsync(List<DoctorFix> fixes, Terminal terminal)
    {
        var output = terminal.Out;
        var runnable = fixes.Where(f => f.Run is not null).ToList();

        output.WriteLine();

        if (runnable.Count == 0)
        {
            output.WriteLine("--fix: none of these is something cueline can install; they are yours to do.");

            return false;
        }

        if (!terminal.Interactive)
        {
            output.WriteLine("--fix: nothing was installed — there is no terminal to ask in (input is redirected, or this is CI).");
            output.WriteLine("Run the commands above yourself, where you can see what they do.");

            return false;
        }

        var left = fixes.Count - runnable.Count;

        foreach (var each in runnable)
        {
            if (each.Notice is not null && await each.Notice() is { } notice)
                output.WriteLine(notice);

            if (!terminal.Confirm(each.Asks ?? $"Run '{each.Command}' now?", atEnd: false))
            {
                left++;
                continue;
            }

            output.WriteLine();

            if (await each.Run!() != 0)
                left++;

            output.WriteLine();
        }

        output.WriteLine(left == 0
            ? "All fixed. Open a new terminal if anything was installed, and run cueline doctor again."
            : $"{left} thing(s) still to sort out — see above.");

        return left == 0;
    }

    /// <summary>
    /// Asks the tool itself whether it is there. Looking along the PATH by hand would miss the
    /// shims, aliases and wrappers people actually install these things as — but where the PATH
    /// does name it, that is printed too, so "which ffmpeg is it using?" has an answer.
    /// </summary>
    private static async Task<bool> FoundAsync(string command, string what, IMachine machine, TextWriter output)
    {
        if (!await machine.StartsAsync(command))
        {
            output.WriteLine($"{command,-16} MISSING — {what}");

            return false;
        }

        var where = machine.Which(command);

        output.WriteLine(where is null ? $"{command,-16} found" : $"{command,-16} found  {where}");

        return true;
    }
}
