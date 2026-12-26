namespace Cueline.Cli.Commands;

internal static partial class Init
{
    /// <summary>What a voice is called until somebody chooses one, when there is none to suggest.</summary>
    private const string NoVoiceYet = "choose-one-with-cueline-voices";

    /// <summary>The folder the example story goes in, inside the project.</summary>
    public const string ExampleFolder = "Films";

    /// <summary>A voice to start with, or a name that says to choose one.</summary>
    /// <param name="engine">The speech engine.</param>
    /// <param name="language">A language as the options hold it, already canonical: they become cueline.json as they are.</param>
    internal static string SuggestedVoice(string engine, string language)
        => VoiceChoices.Suggest(engine, Language.Parse(language)) is { Length: > 0 } voice ? voice : NoVoiceYet;

    /// <summary>The version of Playwright this Cueline is built on.</summary>
    private static string PlaywrightVersion()
        => typeof(Microsoft.Playwright.IPage).Assembly.GetName().Version?.ToString(3)
            ?? throw new InvalidOperationException("The Playwright assembly carries no version.");

    /// <summary>
    /// Adds Cueline to a test project that already exists: its package references, <c>cueline.json</c>,
    /// <c>.cueline/</c> and, unless told not to, an example story. Never overwrites a file; a file that
    /// is already there is kept, and said to be.
    /// </summary>
    /// <param name="project">The project.</param>
    /// <param name="fromFlags">What the flags said, before any question.</param>
    /// <param name="flags">The flags only adding uses.</param>
    /// <param name="ask">Whether there is a person to ask.</param>
    /// <param name="terminal">Where the questions and the report go.</param>
    /// <param name="confirm">
    /// Whether to ask before changing the project — the switch, and the changes as a whole — even when
    /// flags answered the other questions: a flag for the languages is not a yes to rewriting the
    /// project file. <c>null</c> follows <paramref name="ask"/>.
    /// </param>
    public static int AddTo(TestProject project, InitOptions fromFlags, InitFlags flags, bool ask, Terminal terminal, bool? confirm = null)
    {
        var check = CheckBeforeAdding(project, fromFlags, flags, terminal, ask, confirm);
        var output = terminal.Out;
        var found = project.Framework
            ?? throw new CuelineException($"{project.FileName} is not a test project: it references none of xUnit, NUnit or MSTest.");

        output.WriteLine($"{project.FileName} is an existing {found} test project: Cueline is added to it, no new project is made.");

        // Before the first question: a project that cannot take Cueline is said to be so straight away.
        var target = fromFlags.Target;
        var plan = AddingPlan.For(project, Version(), PlaywrightVersion(), fromFlags.Driver, target);

        // A project built for Windows could film either, so at a keyboard it is asked — first, since the
        // switch below names the adapter it is for. Any other project films the web, and is not asked.
        if (ask && target == FilmTarget.Web && AddingPlan.CanFilmDesktop(project))
        {
            output.WriteLine();
            target = InitWizard.AskTarget(terminal);

            if (target == FilmTarget.Desktop)
                plan = AddingPlan.For(project, Version(), PlaywrightVersion(), BrowserDriver.Playwright, target);
        }

        if (!SwitchAgreed(plan, flags, check, terminal))
        {
            output.WriteLine($"Nothing was changed. {AddingPlan.Adapter(found.Framework, fromFlags.Driver, target)} cannot run on {found}.");

            return 1;
        }

        var options = fromFlags with { Framework = found.Framework, Target = target };
        var example = flags.Example ?? true;
        var (storyFile, pageFile) = ExampleFiles(options);

        if (ask)
        {
            output.WriteLine();

            // The switch, when there is one, is asked before the driver: it is the one answer that can end
            // the run, and "no" there should cost nothing more. A driver the project cannot take is
            // refused as soon as it is named, not after the questions about the films. A desktop story
            // drives no browser: its wizard asks for the program instead, and the window object is
            // named after it, so the example is described rather than named.
            var (filming, wanted) = InitWizard.AskToAdd(
                terminal,
                target == FilmTarget.Desktop ? $"{storyFile} and a window object beside it" : $"{storyFile} and {pageFile}",
                driver => plan = AddingPlan.For(project, Version(), PlaywrightVersion(), driver),
                target);

            options = filming with { Framework = options.Framework, Start = filming.Start ?? options.Start };
            example = wanted;
        }

        options.Checked();

        var files = FilesFor(project, options, example);

        output.WriteLine();
        Describe(plan, files, options, output);
        output.WriteLine();

        if (Stopped(flags.DryRun, check, terminal) is { } exit)
            return exit;

        Apply(plan, project);

        foreach (var file in files.Where(f => f.Content is not null))
            Write(project.Folder, file.Path, file.Content!, project.RootNamespace);

        Added(project, options, files, output);
        Cautions(options, output);

        return 0;
    }

    /// <summary>
    /// Checks what both ways of adding are given, and says whether to ask before changing anything:
    /// <paramref name="confirm"/>, or <paramref name="ask"/> when it is <c>null</c>.
    /// </summary>
    private static bool CheckBeforeAdding(object project, InitOptions fromFlags, InitFlags flags, Terminal terminal, bool ask, bool? confirm)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(fromFlags);
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(terminal);

        return confirm ?? ask;
    }

    /// <summary>
    /// Whether the project may be switched to the test framework version Cueline's adapter needs: said
    /// by <c>--switch</c>, asked when <paramref name="check"/>, yes otherwise. Yes when there is nothing to switch.
    /// </summary>
    private static bool SwitchAgreed(AddingPlan plan, InitFlags flags, bool check, Terminal terminal)
    {
        if (plan.Switch.Count == 0)
            return true;

        var output = terminal.Out;

        output.WriteLine();
        output.WriteLine(plan.Why);

        foreach (var change in plan.Switch)
            output.WriteLine($"  {change}");

        var framework = plan.Found.Framework == TestFramework.XUnit
            ? plan.Found.Framework.DisplayName()
            : $"{plan.Found.Framework.DisplayName()} {plan.Switch[0].Version}";

        return flags.Switch ?? (!check || terminal.Confirm($"Switch the project to {framework}?"));
    }

    /// <summary>Makes the plan's package changes to the project file, and saves it when there are any.</summary>
    private static void Apply(AddingPlan plan, TestProject project)
    {
        foreach (var change in plan.Changes)
        {
            if (change.FromId is null)
                project.Add(change.Id, change.Version);
            else
                project.Change(change.FromId, change.Id, change.Version);
        }

        if (plan.Changes.Any())
            project.Save();
    }

    private static (string Story, string Page) ExampleFiles(InitOptions options)
        => ($"{ExampleFolder}/HowToGetStarted.cs", $"{ExampleFolder}/{Path.GetFileName(Templates.PageFor(options)!.Value.File)}");

    /// <summary>Every file adding would write, and every one it keeps because it is already there.</summary>
    private static List<PlannedFile> FilesFor(TestProject project, InitOptions options, bool example)
    {
        var files = PlanCuelineFiles(project.Folder, options);

        if (!example)
            return files;

        var (storyFile, pageFile) = ExampleFiles(options);
        var there = new[] { storyFile, pageFile }.Where(f => File.Exists(Path.Combine(project.Folder, f))).ToList();

        // Both or neither: a story without its page object, or beside somebody else's, would not build.
        if (there.Count > 0)
        {
            files.Add(new PlannedFile(string.Join(" and ", there), null, "already there, so the example is left out; nothing is overwritten"));

            return files;
        }

        var space = $"{Templates.NamePlaceholder}.{ExampleFolder}";
        var usings = project.ImplicitUsings ? string.Empty : "using System;\nusing System.Collections.Generic;\nusing System.Threading.Tasks;\n\n";
        var story = usings + Templates.StoryFor(options)
            .Replace($"\nusing {Templates.NamePlaceholder}.Pages;\n", string.Empty, StringComparison.Ordinal)
            .Replace($"namespace {Templates.NamePlaceholder}.Stories;", $"namespace {space};", StringComparison.Ordinal);
        var page = usings + Templates.PageFor(options)!.Value.Content
            .Replace($"namespace {Templates.NamePlaceholder}.Pages;", $"namespace {space};", StringComparison.Ordinal);

        files.Add(new PlannedFile(storyFile, story, "the steps, and what is said over each"));
        files.Add(new PlannedFile(pageFile, page, options.Target == FilmTarget.Desktop ? "the window, in the words the product uses" : "the page, in the words the product uses"));

        return files;
    }

    /// <summary>Everything that will change, one line each, before anything does.</summary>
    private static void Describe(AddingPlan plan, List<PlannedFile> files, InitOptions options, TextWriter output)
    {
        output.WriteLine($"About to change {plan.Project.FileName}:");

        foreach (var change in plan.Changes)
            output.WriteLine($"  {change}");

        foreach (var line in plan.Kept)
            output.WriteLine($"  {line}");

        output.WriteLine($"and, beside it in {plan.Project.Folder}:");
        ListPlanned(files, 28, output);
        output.WriteLine("with these settings in cueline.json:");
        InitWizard.SummariseSettings(options, output);
    }

    private static void Added(TestProject project, InitOptions options, List<PlannedFile> files, TextWriter output)
    {
        var framework = project.TargetFrameworks.FirstOrDefault(t => !t.Contains('$', StringComparison.Ordinal)) ?? "net10.0";
        var story = files.Any(f => f.Content is not null && f.Path.EndsWith("HowToGetStarted.cs", StringComparison.Ordinal));

        output.WriteLine($"Added Cueline to {project.FileName} ({AddingPlan.Adapter(options.Framework, options.Driver, options.Target)} {Version()}).");
        output.WriteLine();
        output.WriteLine(Next(project.Folder));
        output.WriteLine("  dotnet build");

        // A desktop story drives no browser; what it needs is ffmpeg, which records the window.
        if (options.Target == FilmTarget.Desktop)
            output.WriteLine("  cueline install ffmpeg        records the application's window; ffprobe, with it, times the speech");
        else
            BrowserStep(options, output);

        output.WriteLine("  cueline doctor                what this machine is still missing, and the command for each");

        if (story)
        {
            output.WriteLine($"  cueline render bin/Debug/{framework}/{project.AssemblyName}.dll how-to-get-started");
            output.WriteLine();
            output.WriteLine("'dotnet test' plays the story without filming it.");
        }

        output.WriteLine(WhereScriptsGo);
    }

    /// <summary>What a new project would be, file by file, for <c>--dry-run</c>.</summary>
    private static int DryRun(string target, InitOptions options, TextWriter output)
    {
        options.Checked();

        var name = Unclashing(options.Name is { Length: > 0 } chosen ? Identifier(chosen) : Name(target));
        var files = Files(name, options);
        var existing = ExistingIn(target, files);

        output.WriteLine($"Would write {name} into {target}:");

        foreach (var file in files.Keys)
            output.WriteLine($"  {(existing.Contains(file) ? "!" : "+")} {file.Replace('\\', '/')}{(existing.Contains(file) ? "  already there — init would refuse and write nothing" : string.Empty)}");

        InitWizard.SummariseDriver(options, output);
        InitWizard.SummariseSettings(options, output);
        output.WriteLine();
        output.WriteLine("Dry run: nothing was written.");

        return 0;
    }
}
