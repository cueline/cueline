namespace Cueline.Cli.Commands;

internal static partial class Init
{
    /// <summary>
    /// Adds Cueline to an npm project whose tests run on Playwright Test: <c>cueline.json</c>, with
    /// <c>"test": { "command": "npx playwright test" }</c> so <c>cueline render</c> plays the stories
    /// without .NET, <c>.cueline/</c> and, unless told not to, an example story in TypeScript.
    /// <c>package.json</c> is not touched — npm installs <c>@cueline/e2e</c>, and the report says how.
    /// Never overwrites a file; a file that is already there is kept, and said to be.
    /// </summary>
    /// <param name="project">The npm project.</param>
    /// <param name="fromFlags">What the flags said, before any question.</param>
    /// <param name="flags">The flags only adding uses.</param>
    /// <param name="ask">Whether there is a person to ask.</param>
    /// <param name="terminal">Where the questions and the report go.</param>
    /// <param name="confirm">Whether to ask before writing anything; <c>null</c> follows <paramref name="ask"/>.</param>
    public static int AddToNode(NodeProject project, InitOptions fromFlags, InitFlags flags, bool ask, Terminal terminal, bool? confirm = null)
    {
        var check = CheckBeforeAdding(project, fromFlags, flags, terminal, ask, confirm);
        var output = terminal.Out;
        var storyFile = project.ExampleStory();

        output.WriteLine("package.json is a Playwright Test project: Cueline is added beside its tests, and no .NET project is made.");

        var options = fromFlags with { Target = FilmTarget.Web, TestCommand = NodeProject.TestCommand };
        var example = flags.Example ?? true;

        if (ask)
        {
            output.WriteLine();

            var (filming, wanted) = InitWizard.AskToAdd(terminal, storyFile, driverChosen: null);

            options = filming with { Start = options.Start, TestCommand = options.TestCommand };
            example = wanted;
        }

        options.Checked();

        var files = NodeFilesFor(project, options, example ? storyFile : null);

        output.WriteLine();
        output.WriteLine($"About to add, in {project.Folder}:");
        ListPlanned(files, 36, output);

        output.WriteLine("with these settings in cueline.json:");
        output.WriteLine($"  test         {NodeProject.TestCommand}");
        InitWizard.SummariseSettings(options, output);
        output.WriteLine();

        if (Stopped(flags.DryRun, check, terminal) is { } exit)
            return exit;

        foreach (var file in files.Where(f => f.Content is not null))
            Write(project.Folder, file.Path, file.Content!, string.Empty);

        AddedToNode(project, files, output);
        Cautions(options, terminal.Out);

        return 0;
    }

    /// <summary>Every file adding to an npm project would write, and every one it keeps because it is already there.</summary>
    private static List<PlannedFile> NodeFilesFor(NodeProject project, InitOptions options, string? storyFile)
    {
        var files = PlanCuelineFiles(project.Folder, options, $"\"test\": {{ \"command\": \"{NodeProject.TestCommand}\" }}");

        if (storyFile is not null)
        {
            if (File.Exists(Path.Combine(project.Folder, storyFile)))
                files.Add(new PlannedFile(storyFile, null, "already there, so the example is left out; nothing is overwritten"));
            else
                files.Add(new PlannedFile(storyFile, Templates.TypeScriptStoryFor(options), "the steps, and what is said over each"));
        }

        return files;
    }

    private static void AddedToNode(NodeProject project, List<PlannedFile> files, TextWriter output)
    {
        var story = files.Any(f => f.Content is not null && f.Path.Contains("how-to-get-started", StringComparison.Ordinal));

        output.WriteLine($"Added Cueline to the Playwright Test project in {project.Folder}.");
        output.WriteLine();
        output.WriteLine(Next(project.Folder));

        if (!project.DeclaresE2e)
            output.WriteLine($"  npm install --save-dev {NodeProject.E2ePackage,-14} the stories' steps, camera and recording");

        output.WriteLine($"  {NodeProject.InstallBrowser,-37} the Chromium build this project's Playwright drives");
        output.WriteLine("  cueline doctor                        what this machine is still missing, and the command for each");

        if (story)
        {
            output.WriteLine("  cueline render how-to-get-started");
            output.WriteLine();
            output.WriteLine($"'{NodeProject.TestCommand}' plays the story without filming it.");
        }

        output.WriteLine(WhereScriptsGo);
    }
}
