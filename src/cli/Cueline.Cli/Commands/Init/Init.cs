using System.Text;
using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Writes a project with a first story to fill in.
/// <para>
/// Everything it produces is meant to be changed, but nothing has to be changed first: the scaffold's
/// story films a real public site, so the very next command makes a film. A starting point that needs
/// an application, an address and a voice before it does anything is where people give up.
/// </para>
/// <para>
/// Run at a keyboard with nothing but a folder, it asks — the way <c>npm init</c> and
/// <c>dotnet new</c>'s interactive templates do — and every question has an answer already filled in.
/// Given flags, <c>--yes</c>, or no keyboard at all (a pipe, a CI runner), it asks nothing and writes
/// what the flags say.
/// </para>
/// </summary>
internal static partial class Init
{
    /// <summary>
    /// From the command line: asks when there is somebody to ask and nothing was said on the command
    /// line, and otherwise writes straight away.
    /// </summary>
    public static int Start(
        string? directory, string? highlight, string? scroll, string? framework, bool yes, Terminal terminal,
        string? target = null, string? start = null, string? languages = null, InitFlags? flags = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        flags ??= new InitFlags();

        var answered = flags.AnswersAQuestion
            || new[] { highlight, scroll, framework, target, start, languages }.Any(f => f is not null);
        var confirm = !yes && !flags.DryRun && terminal.Interactive;
        var ask = confirm && !answered;

        var named = NamedProject(directory, flags);
        var existing = named is not null
            ? TestProject.Open(named)
            : TestProject.FindIn(Path.GetFullPath(directory ?? Directory.GetCurrentDirectory()));

        if (existing is not null)
        {
            RefuseForExisting(existing, target, framework, flags);

            return AddTo(existing, flags.ApplyTo(Options(highlight, scroll, framework, target, start, languages)), flags, ask, terminal, confirm);
        }

        // An npm project on Playwright Test gets Cueline beside its own tests, the same way: no .NET
        // project is made in a folder whose tests are TypeScript.
        if (named is null && NodeProject.FindIn(Path.GetFullPath(directory ?? Directory.GetCurrentDirectory())) is { UsesPlaywrightTest: true } node)
        {
            RefuseForNode(node, target, framework, flags);

            return AddToNode(node, flags.ApplyTo(Options(highlight, scroll, framework, target, start, languages)), flags, ask, terminal, confirm);
        }

        return ask
            ? AskAndWrite(directory, terminal)
            : Run(directory, highlight, scroll, framework, target, start, languages, terminal.Out, flags);
    }

    /// <summary>
    /// The test project named, the folder's one or the one given: it gets Cueline added to it instead of
    /// a second project beside it. <c>cueline init Tests.csproj</c> names it as <c>--project</c> does.
    /// </summary>
    private static string? NamedProject(string? directory, InitFlags flags)
    {
        if (flags.Project is not null && directory is not null)
            throw new CuelineException($"Give either a folder ({directory}) or --project {flags.Project}, not both.");

        return flags.Project
            ?? (directory is not null && directory.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) && File.Exists(directory) ? directory : null);
    }

    /// <summary>Refuses flags that contradict the test project Cueline is added to.</summary>
    private static void RefuseForExisting(TestProject existing, string? target, string? framework, InitFlags flags)
    {
        // --driver names a browser library; a desktop story drives none, so any --driver is a mistake.
        if (Targets.Parse(target) == FilmTarget.Desktop && flags.Driver is not null)
            throw new CuelineException($"--driver {flags.Driver} is for web stories; a desktop story drives no browser. Leave --driver out, or use --target web.");

        if (framework is not null && existing.Framework is { } found && TestFrameworks.Parse(framework) != found.Framework)
            throw new CuelineException($"{existing.FileName} is written in {found}, not {framework}. Leave --framework out: cueline init reads it from the project.");
    }

    /// <summary>Refuses flags that contradict the Playwright Test project Cueline is added to.</summary>
    private static void RefuseForNode(NodeProject node, string? target, string? framework, InitFlags flags)
    {
        if (Targets.Parse(target) != FilmTarget.Web)
            throw new CuelineException("A Playwright Test project films a web application. For a desktop project, run cueline init --target desktop in an empty folder.");

        if (framework is not null)
            throw new CuelineException($"{Path.Combine(node.Folder, "package.json")} is a Playwright Test project: its stories are TypeScript, on @cueline/e2e. Leave --framework out; it is for .NET test projects.");

        if (flags.Driver is not null && Drivers.Parse(flags.Driver) != BrowserDriver.Playwright)
            throw new CuelineException($"{Path.Combine(node.Folder, "package.json")} is a Playwright Test project: Playwright drives its browser. Leave --driver out; Selenium is for .NET test projects.");
    }

    /// <summary>Asks for a new project's settings at the keyboard, then writes it; 1 when the person gives up.</summary>
    private static int AskAndWrite(string? directory, Terminal terminal)
    {
        var folder = Path.GetFullPath(directory ?? Directory.GetCurrentDirectory());

        // Before the first question, not after the last: ten answers given for a folder that turns out
        // to be full are ten answers wasted.
        Refuse(folder, ExistingIn(folder, Files(Name(folder), new InitOptions())));

        var options = InitWizard.Ask(terminal, folder, Unclashing(Name(folder)), new RealMachine());

        return options is null ? 1 : Write(folder, options, terminal.Out);
    }

    /// <inheritdoc cref="Init"/>
    public static int Run(
        string? directory, string? highlight = null, string? scroll = null, string? framework = null,
        string? target = null, string? start = null, string? languages = null, TextWriter? output = null,
        InitFlags? flags = null)
    {
        var options = (flags ?? new InitFlags()).ApplyTo(Options(highlight, scroll, framework, target, start, languages));
        var folder = Path.GetFullPath(directory ?? Directory.GetCurrentDirectory());

        return flags?.DryRun == true
            ? DryRun(folder, options, output ?? Console.Out)
            : Write(folder, options, output ?? Console.Out);
    }

    /// <summary>
    /// The options the command line's flags describe. Checked before anything is written, so a typo
    /// costs a retyped command and not a half-made project to clean up.
    /// </summary>
    private static InitOptions Options(
        string? highlight, string? scroll, string? framework, string? target, string? start, string? languages)
    {
        var spoken = languages is null
            ? null
            : InitWizard.Languages(languages)
                ?? throw new CuelineException($"--languages {languages}: give language codes such as en, pl or en-GB, separated by commas.");

        var options = new InitOptions
        {
            Highlight = Highlights.Parse(highlight),
            Scroll = Scrolls.Parse(scroll),
            Framework = TestFrameworks.Parse(framework),
            Target = Targets.Parse(target),
            Start = InitOptions.CleanStart(start),
        };

        if (spoken is not null)
            options = options with
            {
                Languages = spoken,
                Voices = spoken.ToDictionary(l => l, l => new VoiceEntry("piper", SuggestedVoice("piper", l)), StringComparer.Ordinal),
            };

        return options;
    }

    /// <summary>Writes the project <paramref name="options"/> describe into <paramref name="target"/>.</summary>
    public static int Write(string target, InitOptions options, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);

        options.Checked();

        var name = Unclashing(options.Name is { Length: > 0 } chosen ? Identifier(chosen) : Name(target));
        var files = Files(name, options);

        // Nothing is overwritten, ever. Somebody running this in the wrong folder should lose
        // a minute, not their work.
        Refuse(target, ExistingIn(target, files));

        foreach (var (file, template) in files)
            Write(target, file, template, name);

        Report(target, name, options, output);

        return 0;
    }

    /// <summary>Every file of the project, by its path in the project.</summary>
    private static Dictionary<string, string> Files(string name, InitOptions options)
    {
        var (file, content) = Templates.PageFor(options)!.Value;

        var cueline = CuelineFiles(options);
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [$"{name}.csproj"] = Templates.ProjectFor(options.Framework, options.Driver, options.Target),
            [cueline[0].Path] = cueline[0].Content,
            [Path.Combine("Stories", "HowToGetStarted.cs")] = Templates.StoryFor(options),
            [file] = content,
            [".gitignore"] = Templates.Ignore,
            ["README.md"] = Templates.ReadmeFor(options),
        };

        foreach (var (path, template, _) in cueline[1..])
            files[path] = template;

        return files;
    }

    /// <summary>
    /// Cueline's own files, in every project it writes or is added to: <c>cueline.json</c> and one folder
    /// for everything else, like .github or .vscode — scripts and assets committed, the cache never.
    /// </summary>
    private static (string Path, string Content, string? Note)[] CuelineFiles(InitOptions options, string? configNote = null) =>
    [
        (ProjectRoot.MarkerFileName, Templates.ConfigFor(options), configNote),
        ($"{ProjectPaths.FolderName}/.gitignore", Templates.CuelineIgnore, $"keeps {ProjectPaths.DefaultCache}/ out of git"),
        ($"{ProjectPaths.FolderName}/scripts/.gitkeep", Templates.Keep, null),
        ($"{ProjectPaths.FolderName}/assets/.gitkeep", Templates.Keep, null),
    ];

    /// <summary>A file adding writes, or keeps: <see cref="Content"/> is <c>null</c> for one kept, with <see cref="Note"/> saying why.</summary>
    private sealed record PlannedFile(string Path, string? Content, string? Note);

    /// <summary>Cueline's own files for a project in <paramref name="folder"/>: each written, or kept when it is there already.</summary>
    private static List<PlannedFile> PlanCuelineFiles(string folder, InitOptions options, string? configNote = null)
        => [.. CuelineFiles(options, configNote).Select(f => File.Exists(Path.Combine(folder, f.Path))
            ? new PlannedFile(f.Path, null, "already there, kept as it is")
            : new PlannedFile(f.Path, f.Content, f.Note))];

    /// <summary>The planned files, one line each: <c>+</c> written, <c>=</c> kept.</summary>
    private static void ListPlanned(List<PlannedFile> files, int width, TextWriter output)
    {
        foreach (var file in files)
        {
            var mark = file.Content is null ? "=" : "+";

            output.WriteLine(file.Note is null ? $"  {mark} {file.Path}" : $"  {mark} {file.Path.PadRight(width)} {file.Note}");
        }
    }

    /// <summary>Stops before any change on a dry run (0) or a "no" (1); <c>null</c> to go on.</summary>
    private static int? Stopped(bool dryRun, bool confirm, Terminal terminal)
    {
        if (dryRun)
        {
            terminal.Out.WriteLine("Dry run: nothing was changed.");

            return 0;
        }

        if (confirm && !terminal.Confirm("Make these changes?"))
        {
            terminal.Out.WriteLine("Nothing was changed.");

            return 1;
        }

        return null;
    }

    /// <summary>"Next:" when the project is the folder the command was run in, "Next, in …:" otherwise.</summary>
    private static string Next(string folder)
        => ProjectPaths.SamePlace(folder, Directory.GetCurrentDirectory()) ? "Next:" : $"Next, in {folder}:";

    private const string WhereScriptsGo =
        $"Scripts and assets go in {ProjectPaths.DefaultScripts}/ and {ProjectPaths.DefaultAssets}/; {ProjectPaths.DefaultCache}/ is never committed.";

    private static List<string> ExistingIn(string target, Dictionary<string, string> files)
        => files.Keys.Where(f => File.Exists(Path.Combine(target, f))).ToList();

    private static void Refuse(string target, List<string> existing)
    {
        if (existing.Count > 0)
            throw new RenderException(
                $"'{target}' already has {string.Join(", ", existing)}. Nothing was written — run " +
                "this in an empty folder, or name one: cueline init my-tutorials");
    }

    private static void Write(string target, string file, string template, string name)
    {
        var path = Path.Combine(target, file);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var content = template
            .Replace(Templates.NamePlaceholder, name, StringComparison.Ordinal)
            .Replace(Templates.VersionPlaceholder, Version(), StringComparison.Ordinal)
            .ReplaceLineEndings("\n");

        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>A namespace and an assembly name, taken from the folder.</summary>
    public static string Name(string target) => Identifier(new DirectoryInfo(target).Name);

    /// <summary>
    /// A namespace and an assembly name, made from whatever someone called the thing.
    /// <para>
    /// Folders are named the way folders are named, and none of those ways is a legal identifier:
    /// <c>my-tutorials</c>, <c>help_videos</c>, <c>2024 guides</c>. Each part becomes a word, so
    /// <c>my-tutorials</c> reads as <c>MyTutorials</c> rather than <c>Mytutorials</c>, and a name
    /// starting with a digit gets a word in front of it.
    /// </para>
    /// </summary>
    public static string Identifier(string text)
    {
        var parts = Separators()
            .Split(text ?? string.Empty)
            .Select(p => Illegal().Replace(p, string.Empty))
            .Where(p => p.Length > 0)
            .Select(p => char.ToUpperInvariant(p[0]) + p[1..]);

        var name = string.Concat(parts);

        if (name.Length == 0)
            return "Tutorials";

        return char.IsDigit(name[0]) ? "Tutorials" + name : name;
    }

    /// <summary>
    /// Package ids in the scaffold's graph that a project name could collide with — only the ones without
    /// a dot, since <see cref="Identifier"/> leaves none. NuGet compares ids without regard to case, so a
    /// project called <c>Cueline</c> or <c>Nunit</c> stops restore with a cycle (NU1108) before anything
    /// compiles.
    /// </summary>
    private static readonly HashSet<string> Taken = new(StringComparer.OrdinalIgnoreCase) { "Cueline", "NUnit", "NUnit3TestAdapter" };

    /// <summary>The name, or the name with "Tutorials" after it when it is a package the project references.</summary>
    public static string Unclashing(string name) => Taken.Contains(name) ? name + "Tutorials" : name;

    /// <summary>
    /// The version of Cueline that wrote the scaffold, so the project it makes matches the tool
    /// running it rather than whatever happens to be newest.
    /// </summary>
    private static string Version() => PackageVersion.Current;

    private static void Report(string target, string name, InitOptions options, TextWriter output)
    {
        var desktop = options.Target == FilmTarget.Desktop;
        var kind = $"{(desktop ? "a desktop" : "an")} {options.Framework.DisplayName()} project"
            + (!desktop && options.Driver == BrowserDriver.Selenium ? " on Selenium WebDriver" : string.Empty);

        output.WriteLine($"Wrote {name} into {target}: {kind} ({AddingPlan.Adapter(options.Framework, options.Driver, options.Target)})");
        output.WriteLine();
        output.WriteLine("Next:");
        output.WriteLine("  dotnet build");

        if (options.Target == FilmTarget.Web)
            BrowserStep(options, output);

        output.WriteLine("  cueline doctor               what this machine is still missing, and the command for each");
        output.WriteLine($"  cueline render {Templates.Output(options)}/{name}.dll how-to-get-started");
        output.WriteLine();

        Cautions(options, output);

        output.WriteLine("'dotnet test' plays the story without filming it.");
        output.WriteLine(WhereScriptsGo);

        // Only to someone who was not asked: the wizard offered the choice already.
        if (options is { Name: null, Target: FilmTarget.Web, Framework: TestFramework.XUnit, Driver: BrowserDriver.Playwright })
            output.WriteLine("NUnit or MSTest instead: cueline init --framework nunit|mstest");
    }

    /// <summary>What to check before publishing a film read by the voices chosen.</summary>
    private static void Cautions(InitOptions options, TextWriter output)
    {
        foreach (var caution in options.Languages.Select(l => VoiceChoices.Caution(options.Voices[l].Engine, options.Voices[l].Voice)).OfType<string>().Distinct(StringComparer.Ordinal))
            output.WriteLine(caution);
    }

    /// <summary>
    /// The "Next" line about the browser: Playwright's Chromium is one command away, while Selenium
    /// starts the Chrome already on the machine and Selenium Manager fetches its driver by itself, so
    /// there is nothing to run — and a command that does nothing would only teach people to skip lines.
    /// </summary>
    private static void BrowserStep(InitOptions options, TextWriter output)
        => output.WriteLine(options.Driver == BrowserDriver.Selenium
            ? "  (no browser to install)       Selenium drives your Chrome; Selenium Manager fetches its driver on the first run"
            : "  cueline install browsers      the Chromium build this project's Playwright drives");

    [GeneratedRegex(@"[^A-Za-z0-9]")]
    private static partial Regex Illegal();

    [GeneratedRegex(@"[^A-Za-z0-9]+")]
    private static partial Regex Separators();
}
