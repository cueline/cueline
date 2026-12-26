using System.Diagnostics;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Scan;

namespace Cueline.Cli.Commands;

internal static partial class Render
{
    /// <summary>Measures and records on this desktop, as without isolation.</summary>
    private static async Task RecordHereAsync(Workspace workspace, Played story, Language? language, bool measure, CancellationToken cancel)
    {
        if (measure)
            await MeasureAsync(workspace, story, cancel);

        // A story whose interface is translated is filmed once per language: one recording could
        // only ever be right for one of them. Everything else is filmed once and dubbed.
        if (story.PerLanguage)
        {
            foreach (var spoken in language is { } only ? [only.Value] : story.Languages)
                await RecordAsync(workspace, story, spoken, cancel);
        }
        else
        {
            await RecordAsync(workspace, story, null, cancel);
        }
    }

    /// <summary>
    /// Plays the story once without filming it, to find out how long each action takes.
    /// <para>
    /// Only when the answer is missing or belongs to an older version of the story. The story's own
    /// fingerprint decides, so editing one step costs one measuring run and editing nothing costs
    /// nothing.
    /// </para>
    /// <para>
    /// What it buys: a step can wait <b>before</b> acting, so the action ends as the sentence ends.
    /// Without it the click lands at once and the viewer watches a still screen until the narrator
    /// finishes — correct, and not how anybody explains anything.
    /// </para>
    /// </summary>
    private static async Task MeasureAsync(Workspace workspace, Played story, CancellationToken cancel)
    {
        var folder = workspace.ArtifactsFor(story.Slug);
        var fingerprint = ActionsFile.Fingerprint(folder);

        if (ActionsFile.TryRead(folder, fingerprint) is not null)
            return;

        Console.WriteLine($"measuring  {story.Name}");

        await PlayAsync(workspace, story, language: null, RunKind.Measure, cancel);
    }

    /// <summary>
    /// The written guide alone: the story played once, each step photographed as it settles, and the
    /// page written from those pictures.
    /// <para>
    /// No narration — the words are the story's own, read without a speech engine — no measuring run,
    /// no recording and no ffmpeg. What is left is one quick browser run, which is what makes it cheap
    /// enough to refresh the guide on every build. A film already in the folder is left as it is.
    /// </para>
    /// </summary>
    private static async Task FramesAsync(
        Workspace workspace, string slug, Language? language, IReadOnlyList<string> exports, CancellationToken cancel)
    {
        var folder = await Speak.ReadWithinAsync(workspace, slug, cancel);
        var story = Played.For(workspace, slug);

        // Read as the cut reads it — the story's own settings over cueline.json — so the page shows
        // the brand as it is spelled, not as it is said, and goes where the film's guide goes.
        var told = StepsReader.Read(folder);
        var config = workspace.ConfigFor(told);
        var steps = new Pronunciation(config.ForRendering(workspace.Root).Pronounce).Write(told);
        var films = ProjectPaths.For(workspace.Root, config);
        var number = await workspace.NumberForAsync(slug, config);

        Console.WriteLine("narration  skipped (frames only)");

        // The one --lang named, or every language of the story's steps.json, checked when it was read.
        IReadOnlyList<Language> languages = language is { } only ? [only] : [.. steps.Languages.Select(Language.Parse)];

        // A story whose interface is translated is photographed once per language, as it is filmed;
        // any other story once, for every language.
        var runs = story.PerLanguage
            ? languages.Select(l => ((string?)l.Value, (IReadOnlyList<Language>)[l])).ToList()
            : [((string?)null, languages)];

        foreach (var (run, spokenIn) in runs)
        {
            Console.WriteLine($"stills     {story.Name}{(run is null ? string.Empty : $"  [{run}]")}");

            await PlayAsync(workspace, story, run, RunKind.Frames, cancel);

            var scan = Scan.Mode(config.Encoding.SecretScan.Mode);
            var from = run is null ? folder : Path.Combine(folder, run);
            var stills = Json.Read<StillsDocument>(Path.Combine(from, StillsFile.FileName));

            foreach (var spoken in spokenIn)
            {
                // The slug as it was asked for.
                var place = FilmFiles.For(films, config.Paths.Film, StorySlug.Parse(slug), spoken, number);
                var page = Guide.WriteFromStills(
                    stills, from, steps, spoken, place.Folder, config.Guide.Html, exports, FilmFiles.GuideFor(config.Paths.Film, place),
                    BrandStyle.From(config.Brand, workspace.Paths),
                    Path.Combine(workspace.Paths.Assets, GuideAppendix.FolderName));

                Cut.ReportRedactions(from, spoken);

                var files = FilmFiles.GuideFor(config.Paths.Film, place);
                var pictures = Path.Combine(place.Folder, files.Frames);
                var pages = Guide.PagesOf(place.Folder, files).ToList();

                // The HTML page says what the Markdown one does, and may carry its pictures inside it.
                var (shown, found) = await Scan.BesideAsync(
                    scan, config.Encoding.SecretScan,
                    [.. pages.Where(p => !p.EndsWith(".html", StringComparison.OrdinalIgnoreCase)).Select(p => (p, (IReadOnlyList<string>)File.ReadAllLines(p)))],
                    Directory.Exists(pictures) ? Directory.GetFiles(pictures, "*.png") : [], spoken);

                if (shown.Count > 0)
                {
                    var text = shown.Intersect(pages).Any();

                    foreach (var file in text ? shown.Union(pages) : shown)
                        File.Delete(file);

                    if (!text)
                        Guide.DropPictures(place.Folder, files, shown);

                    throw new RenderException(
                        $"The guide's {(text ? "text" : "pictures")} may show secrets, so {(text ? "the guide was" : "they were")} deleted." +
                        $"{Environment.NewLine}{found}");
                }

                Console.WriteLine(
                    $"guide {spoken,-5}  {stills.Steps.Count(s => s.File is not null)} still(s)" +
                    $"{(exports.Count == 0 ? string.Empty : $" · {string.Join(", ", exports)}")} → {page}");
            }
        }

        // The guide's pictures are on the index of films too, when the project asks for one.
        FilmIndex.AfterFilms(workspace.Root, Console.Out);
    }

    /// <summary>
    /// Runs the one test that plays this story, with filming switched on.
    /// <para>
    /// Handed back to the test runner rather than played here, because playing a story means running
    /// the project's own code — its fixtures, its sign-in, its way of getting to a starting state.
    /// Cueline knows none of that and has no business guessing at it.
    /// </para>
    /// </summary>
    private static Task RecordAsync(Workspace workspace, Played story, string? language, CancellationToken cancel)
    {
        Console.WriteLine($"recording  {story.Name}{(language is null ? string.Empty : $"  [{language}]")}");

        return PlayAsync(workspace, story, language, RunKind.Record, cancel);
    }

    /// <summary>
    /// Plays the story through the project's own test runner — <c>dotnet test</c> for VSTest, the
    /// test application itself for Microsoft.Testing.Platform. See <see cref="TestRunner"/>.
    /// <para>
    /// What the story leaves behind is cleared first and required afterwards, because a test runner
    /// whose filter matched nothing still finishes with exit code 0.
    /// </para>
    /// </summary>
    private static async Task PlayAsync(Workspace workspace, Played story, string? language, RunKind kind, CancellationToken cancel = default)
    {
        try
        {
            await PlayStoryAsync(workspace, story, language, kind, cancel);
        }
        catch (RenderException)
        {
            await ScanFailurePictureAsync(workspace, story.Slug, language);

            throw;
        }
    }

    /// <summary>
    /// Reads the picture of a failed step for secrets and says what it saw. Only a warning whatever the
    /// mode: the run has failed already, and its own error is the one to report.
    /// </summary>
    private static async Task ScanFailurePictureAsync(Workspace workspace, string slug, string? language)
    {
        var work = workspace.ArtifactsFor(slug);
        var picture = Path.Combine(language is null ? work : Path.Combine(work, language), FailureDocument.ScreenshotFileName);
        var entry = workspace.Config.Encoding.SecretScan;

        if (File.Exists(picture) && !string.Equals(entry.Mode?.Trim(), Scan.Off, StringComparison.OrdinalIgnoreCase))
            await Scan.BesideAsync(Scan.Warn, entry, [], [picture], language);
    }

    private static async Task PlayStoryAsync(Workspace workspace, Played story, string? language, RunKind kind, CancellationToken cancel)
    {
        // A story written in any other language is played by its own test command.
        if (story.Found is null)
        {
            await ContractRunner.PlayWithinAsync(workspace, story.Slug, language, kind, output: null, cancel);

            return;
        }

        var type = story.Found.Type.FullName!;
        var host = TestRunner.Detect(workspace.AssemblyPath);
        var commands = TestRunner.Commands(host, workspace.AssemblyPath, type, workspace.Root);
        var shown = host == TestHost.VSTest ? "'dotnet test'" : $"'{Path.GetFileName(workspace.AssemblyPath)}'";
        var work = workspace.ArtifactsFor(story.Slug);
        var evidence = TestRunner.EvidenceFor(work, language, kind);
        var variables = ContractRunner.Environment(workspace.Root, work, story.Slug, language, kind);
        var exitCode = 0;

        TestRunner.ClearEvidence(evidence);
        ContractRunner.ClearFailure(work, language);

        for (var attempt = 0; attempt < commands.Count; attempt++)
        {
            exitCode = await RunAsync(commands[attempt], variables, cancel);

            // A refused command line ran no test, so the next way of asking is safe to try.
            if (exitCode != TestRunner.RefusedCommandLine || attempt == commands.Count - 1)
                break;
        }

        if (exitCode != 0)
        {
            var why = host != TestHost.VSTest && exitCode == TestRunner.ZeroTestsRan
                ? $" No test of '{type}' was found to run."
                : string.Empty;

            throw new RenderException(
                $"The story did not play: {shown} finished with exit code {exitCode}.{why}{ContractRunner.FailureNote(work, language)} " +
                "Nothing was cut, because a film of a run that failed would show the failure.");
        }

        TestRunner.RequireEvidence(evidence, type);
    }

    /// <summary>What to do when there is no <c>dotnet</c> to play a .NET story with.</summary>
    internal const string DotnetMissing =
        "it is not on the PATH. .NET stories are played by the .NET SDK; install it, or put its folder on the PATH. " +
        "Run 'cueline doctor' to see what is missing.";

    private static async Task<int> RunAsync(TestCommand command, IReadOnlyDictionary<string, string> variables, CancellationToken cancel)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = command.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in command.Arguments)
            start.ArgumentList.Add(argument);

        // The same variables a story in any other language is given: the flag for this kind of run,
        // the language, and the folders. The .NET runtime reads the flag and the language and finds
        // the folders on its own; the rest costs nothing. Whatever the shell already had is taken out
        // first, so a stale flag or language never reaches the run.
        ContractRunner.Apply(start.Environment, variables);

        using var process = ContractRunner.Start(start, "'dotnet'", DotnetMissing);

        if (!command.Buffered)
        {
            // Shown as it comes, through here, so secrets are hidden before they reach the console.
            var copied = Task.WhenAll(
                ContractRunner.CopyAsync(process.StandardOutput, Console.Out),
                ContractRunner.CopyAsync(process.StandardError, Console.Error));

            await WaitAsync(process, cancel);

            try
            {
                // A server the tests left running holds the pipes open for good.
                await copied.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
            }
            catch (TimeoutException)
            {
                // What arrived is what there is.
            }

            return process.ExitCode;
        }

        // Both streams read at once, or a full pipe on one of them stops the process for good.
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);

        await WaitAsync(process, cancel);

        // A refusal ran nothing and printed only the help of a command line nobody asked for.
        if (process.ExitCode != TestRunner.RefusedCommandLine)
        {
            Console.Write(SecretDetectors.Hide(await output));
            Console.Error.Write(SecretDetectors.Hide(await errors));
        }

        return process.ExitCode;
    }

    /// <summary>
    /// Waits for a test run to end — or, when <paramref name="cancel"/> fires (a queue's
    /// <c>--timeout</c>), ends it together with everything it started: the application under test is
    /// one of its children, and a run left behind would be in the next film's frame.
    /// </summary>
    internal static Task WaitAsync(Process process, CancellationToken cancel)
        => WaitAsync(process, kill: null, grace: null, cancel);

    /// <inheritdoc cref="WaitAsync(Process, CancellationToken)"/>
    /// <param name="process">The test run.</param>
    /// <param name="kill">Ends the run and everything it started; <see cref="Process.Kill(bool)"/> with the whole tree when <c>null</c>.</param>
    /// <param name="grace">How long to wait for it to be gone once ended; 30 seconds when <c>null</c>.</param>
    /// <param name="cancel">The queue's <c>--timeout</c>.</param>
    /// <exception cref="OperationCanceledException">The time was up, and the run is gone.</exception>
    /// <exception cref="RenderException">
    /// The time was up, and the run could not be ended — a process of the tree refused, or the run was
    /// still there after <paramref name="grace"/>: said as such, never waited on for ever and never
    /// reported as ended.
    /// </exception>
    internal static async Task WaitAsync(Process process, Action<Process>? kill, TimeSpan? grace, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(process);

        try
        {
            await process.WaitForExitAsync(cancel);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            string? failed = null;

            try
            {
                (kill ?? (p => p.Kill(entireProcessTree: true)))(process);
            }
            catch (InvalidOperationException)
            {
                // It ended meanwhile.
            }
            catch (Exception ex) when (ex is AggregateException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                // Kill(entireProcessTree) throws an AggregateException when one process of the tree
                // refused: the rest may be gone, the one that refused is not.
                failed = ex is AggregateException all ? string.Join("; ", all.Flatten().InnerExceptions.Select(e => e.Message)) : ex.Message;
            }

            using var bounded = new CancellationTokenSource(grace ?? TimeSpan.FromSeconds(30));

            try
            {
                await process.WaitForExitAsync(bounded.Token);
            }
            catch (OperationCanceledException)
            {
                failed ??= "it was still running after it was ended";
            }

            if (failed is not null)
                throw new RenderException(
                    $"The test run did not finish in time (--timeout), and could not be ended with everything it started: {failed}. " +
                    "What it started may still be running; close it before the next film.");

            throw;
        }
    }

    /// <summary>
    /// The story being played, as far as playing it needs: its name for the console, whether it is filmed
    /// per language, and — for a .NET story — the class its test is filtered by.
    /// </summary>
    /// <param name="Slug">What it publishes as.</param>
    /// <param name="Name">What the console calls it: the class name, or the slug.</param>
    /// <param name="Found">The class, or <c>null</c> for a story played through <c>"test.command"</c>.</param>
    /// <param name="PerLanguage">Whether it is filmed once per language.</param>
    /// <param name="Languages">The languages it speaks.</param>
    private sealed record Played(string Slug, string Name, FoundStory? Found, bool PerLanguage, IReadOnlyList<string> Languages)
    {
        /// <summary>
        /// Read out of the assembly for a .NET story; out of the <c>steps.json</c> its tests wrote for
        /// any other — which is why this is asked only once that file is there.
        /// </summary>
        public static Played For(Workspace workspace, string slug)
        {
            if (!workspace.IsContract)
            {
                var found = workspace.Story(slug);

                return new Played(slug, found.Type.Name, found, found.Story.PerLanguage, found.Story.Languages);
            }

            var steps = StepsReader.Read(workspace.ArtifactsFor(slug));

            if (!string.Equals(steps.Slug, slug, StringComparison.Ordinal))
                throw new RenderException(
                    $"Asked for '{slug}', the tests described '{steps.Slug}'. A describing run writes the steps of the story " +
                    $"named in {ContractEnvironment.Story} and no other.");

            return new Played(slug, slug, null, steps.PerLanguage, steps.Languages);
        }
    }
}
