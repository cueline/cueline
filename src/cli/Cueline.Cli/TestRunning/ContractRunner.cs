using System.Diagnostics;
using System.Globalization;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// Plays a story written in any language: the project's own test command, told what to do and where
/// to write through the <c>CUELINE_*</c> variables of the recording contract (<c>docs/contract</c>).
/// <para>
/// The .NET path loads the story's assembly to read it and runs <c>dotnet test</c> to play it. This
/// one does neither. It runs <c>"test.command"</c> from <c>cueline.json</c> through the system's shell
/// — <c>npx playwright test</c>, <c>pytest</c>, <c>mvn test</c>, anything — and reads only the files the
/// tests wrote. Nothing in it needs .NET, so the standalone <c>cueline</c> binary makes a film for a
/// project that has none.
/// </para>
/// <para>
/// The rule is the same as on the .NET path: what a run leaves behind is cleared before it and required
/// after it, because a test runner whose filter matched nothing still finishes with exit code 0.
/// </para>
/// </summary>
internal static class ContractRunner
{
    /// <summary>Replaced in <c>"test.command"</c> by the story's slug.</summary>
    public const string StoryPlaceholder = "{story}";

    /// <summary>Replaced in <c>"test.command"</c> by the language being filmed, or by nothing.</summary>
    public const string LanguagePlaceholder = "{lang}";

    /// <summary>
    /// The variables that tell a test what this run is and where its files go — the same for a .NET story
    /// and any other, so the contract is one thing.
    /// </summary>
    /// <param name="root">The project: the folder <c>cueline.json</c> is in.</param>
    /// <param name="work">The story's working folder, or the folder above every story's on a listing run.</param>
    /// <param name="slug">The story, or <c>null</c> on a listing run.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    /// <param name="kind">What the run is for, or <c>null</c> on a listing run.</param>
    public static IReadOnlyDictionary<string, string> Environment(
        string root, string work, string? slug, string? language, RunKind? kind)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ContractEnvironment.Project] = Path.GetFullPath(root),
            [ContractEnvironment.Work] = Path.GetFullPath(work),
            [ContractEnvironment.Out] = Path.GetFullPath(OutFor(work, language)),
        };

        if (slug is not null)
            variables[ContractEnvironment.Story] = slug;

        if (language is not null)
            variables[ContractEnvironment.Language] = language;

        var flag = kind switch
        {
            RunKind.Record => ContractEnvironment.Record,
            RunKind.Measure => ContractEnvironment.Measure,
            RunKind.Frames => ContractEnvironment.Frames,
            RunKind.Describe => ContractEnvironment.Describe,
            _ => ContractEnvironment.List,
        };

        variables[flag] = "1";

        return variables;
    }

    /// <summary>
    /// The command line with <see cref="StoryPlaceholder"/> and <see cref="LanguagePlaceholder"/> filled in.
    /// </summary>
    public static string Expand(string command, string? slug, string? language)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Both are pasted into a line a shell runs, where anything else could run something else.
        foreach (var (placeholder, value) in new[] { (StoryPlaceholder, slug), (LanguagePlaceholder, language) })
        {
            if (value is not null && command.Contains(placeholder, StringComparison.Ordinal) && (value.StartsWith('-') || !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
                throw new RenderException(
                    $"'{value}' cannot be put into \"test.command\": a story's slug and a language are letters, digits, '-' and '_', not starting with '-'.");
        }

        return command
            .Replace(StoryPlaceholder, slug ?? string.Empty, StringComparison.Ordinal)
            .Replace(LanguagePlaceholder, language ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// How to start the command: through <c>sh -c</c>, or <c>cmd /d /s /c</c> on Windows — so <c>npm</c>,
    /// which is a <c>.cmd</c> file there, runs as it does at a prompt — in <c>"test.cwd"</c>, with
    /// <c>"test.env"</c> and Cueline's own variables on top.
    /// </summary>
    public static ProcessStartInfo StartInfo(
        TestEntry test, string root, IReadOnlyDictionary<string, string> variables, string? slug, string? language)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(variables);

        var command = Expand(
            test.Command ?? throw new RenderException("cueline.json has no \"test.command\" to play the story with."),
            slug,
            language);

        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe") { Arguments = $"/d /s /c \"{command}\"" }
            : new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", command } };

        start.UseShellExecute = false;
        start.WorkingDirectory = string.IsNullOrWhiteSpace(test.Cwd) ? root : Path.GetFullPath(Path.Combine(root, test.Cwd));

        foreach (var (name, value) in test.Env)
            start.Environment[name] = value;

        Apply(start.Environment, variables);

        return start;
    }

    /// <summary>
    /// Puts this run's variables into an environment, after taking out every contract variable already
    /// there — inherited from the shell cueline was started in, or set by a project's <c>"test.env"</c>.
    /// Left in, a stale <c>CUELINE_LANG</c> would reach a run meant for every language, or a second
    /// flag a run that must have exactly one.
    /// </summary>
    public static void Apply(IDictionary<string, string?> environment, IReadOnlyDictionary<string, string> variables)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(variables);

        foreach (var name in ContractEnvironment.SetForTests)
            environment.Remove(name);

        foreach (var (name, value) in variables)
            environment[name] = value;
    }

    /// <summary>
    /// Plays one story through <c>"test.command"</c> and checks it left what this kind of run leaves:
    /// <c>steps.json</c>, <c>actions.json</c>, <c>timeline.json</c> or <c>stills.json</c>.
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    /// <param name="kind">What the run is for.</param>
    /// <param name="output">Where the tests' own output goes instead of this console, or <c>null</c> to leave it there.</param>
    internal static Task PlayAsync(Workspace workspace, string slug, string? language, RunKind kind, TextWriter? output = null)
        => PlayWithinAsync(workspace, slug, language, kind, output, CancellationToken.None);

    /// <inheritdoc cref="PlayAsync(Workspace, string, string?, RunKind, TextWriter?)"/>
    /// <param name="workspace">The project.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    /// <param name="kind">What the run is for.</param>
    /// <param name="output">Where the tests' own output goes instead of this console, or <c>null</c> to leave it there.</param>
    /// <param name="cancel">Ends the run, and everything it started, when a queue's <c>--timeout</c> is up.</param>
    internal static async Task PlayWithinAsync(Workspace workspace, string slug, string? language, RunKind kind, TextWriter? output, CancellationToken cancel)
    {
        var work = workspace.ArtifactsFor(slug);
        var evidence = TestRunner.EvidenceFor(work, language, kind);

        Directory.CreateDirectory(Path.GetDirectoryName(evidence)!);
        TestRunner.ClearEvidence(evidence);
        ClearFailure(work, language);

        var exitCode = await RunAsync(workspace, Environment(workspace.Root, work, slug, language, kind), slug, language, output, cancel);

        if (exitCode != 0)
            throw new RenderException(
                $"The story did not play: \"{workspace.Config.Test.Command}\" finished with exit code {exitCode}.{FailureNote(work, language)} " +
                "Nothing was cut, because a film of a run that failed would show the failure.");

        if (!File.Exists(evidence))
            throw new RenderException(
                $"The story did not play: \"{workspace.Config.Test.Command}\" finished without error, but no test wrote " +
                $"{Path.GetFileName(evidence)} into {Path.GetDirectoryName(evidence)}. A test plays the story named in " +
                $"{ContractEnvironment.Story} (here '{slug}') and writes what docs/contract says this run writes. Nothing was cut.");
    }

    /// <summary>
    /// Removes the failure an earlier run of the story reported (<c>failure.json</c> and its screenshot in
    /// <c>CUELINE_OUT</c>), so a run that stops before its tests write anything never reports the last one's.
    /// </summary>
    /// <param name="work">The story's working folder.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    internal static void ClearFailure(string work, string? language)
    {
        var folder = OutFor(work, language);

        if (Directory.Exists(folder))
            FailureFile.Clear(folder);
    }

    /// <summary>
    /// Where the run stopped, as the tests wrote it into <c>failure.json</c> (see <see cref="FailureDocument"/>),
    /// in one sentence for the render's error — or nothing when they wrote none. The same file, whether the
    /// story is .NET or TypeScript, is what <c>cueline mcp</c> hands an agent in full.
    /// </summary>
    /// <param name="work">The story's working folder.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    internal static string FailureNote(string work, string? language)
    {
        var folder = OutFor(work, language);
        FailureDocument? failure;

        try
        {
            failure = FailureFile.TryRead(folder);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            return string.Empty;
        }

        if (failure is null)
            return string.Empty;

        var where = failure.Step is { } n
            ? $"Step {n.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            : failure.Kind == "off-camera" ? "Off-camera work" : "The run";
        var said = Render.Scan.SecretDetectors.Hide(failure.Message).Split('\n', 2)[0].Trim();
        var note = new System.Text.StringBuilder($" {where} failed: {failure.Exception}: {said}");

        if (failure.Locator is { } locator)
            note.Append(CultureInfo.InvariantCulture, $" Waiting for: {Render.Scan.SecretDetectors.Hide(locator)}.");

        if (failure.Source.Count > 0)
            note.Append(CultureInfo.InvariantCulture, $" At: {failure.Source[0]}.");

        if (failure.Screenshot is { } picture)
            note.Append(CultureInfo.InvariantCulture, $" Screenshot: {Path.GetFullPath(Path.Combine(folder, picture))}.");

        note.Append(CultureInfo.InvariantCulture, $" Details: {Path.GetFullPath(Path.Combine(folder, FailureFile.FileName))}.");

        return note.ToString();
    }

    /// <summary>This run's own folder: the story's, or that language's.</summary>
    private static string OutFor(string work, string? language)
        => language is null ? work : Path.Combine(work, language);

    /// <summary>
    /// Asks the tests for every story they have: a listing run, which writes <c>stories.json</c>.
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="output">Where the tests' own output goes instead of this console, or <c>null</c> to leave it there.</param>
    internal static async Task<StoriesDocument> ListAsync(Workspace workspace, TextWriter? output = null)
    {
        var work = workspace.Paths.WorkFor("_");
        var above = Path.GetDirectoryName(work)!;
        var listed = Path.Combine(above, StoriesDocument.FileName);

        Directory.CreateDirectory(above);
        TestRunner.ClearEvidence(listed);

        var exitCode = await RunAsync(workspace, Environment(workspace.Root, above, null, null, null), null, null, output);

        if (exitCode != 0)
            throw new RenderException($"\"{workspace.Config.Test.Command}\" finished with exit code {exitCode} on a listing run.");

        if (!File.Exists(listed))
            throw new RenderException(
                $"\"{workspace.Config.Test.Command}\" finished without error, but nothing wrote {StoriesDocument.FileName} into " +
                $"{above}. With {ContractEnvironment.List} set, the tests list their stories there and play nothing.");

        return Json.Read<StoriesDocument>(listed);
    }

    /// <summary>
    /// Every story the tests list, each read as <c>steps.json</c> on a describing run — what a .NET
    /// assembly says when it is opened: the cues, chapters and release marks of a story in TypeScript or
    /// any other language. One listing run, then one describing run per story.
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="story">Only this story, or <c>null</c> for every one.</param>
    /// <param name="output">Where the tests' own output goes instead of this console, or <c>null</c> to leave it there.</param>
    internal static async Task<(StoriesDocument Listed, IReadOnlyList<StepsDocument> Described)> DescribeAsync(
        Workspace workspace, string? story, TextWriter? output)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        var listed = await ListAsync(workspace, output);

        if (story is not null && listed.Stories.All(s => s.Slug != story))
            throw new RenderException(
                $"No story publishes as '{story}'. The tests listed: " +
                $"{string.Join(", ", listed.Stories.Select(s => s.Slug).Order(StringComparer.Ordinal))}.");

        var described = new List<StepsDocument>();

        foreach (var entry in listed.Stories.Where(s => story is null || s.Slug == story))
        {
            await PlayAsync(workspace, entry.Slug, null, RunKind.Describe, output);
            described.Add(StepsReader.Read(workspace.ArtifactsFor(entry.Slug)));
        }

        return (listed, described);
    }

    private static async Task<int> RunAsync(
        Workspace workspace, IReadOnlyDictionary<string, string> variables, string? slug, string? language, TextWriter? output, CancellationToken cancel = default)
    {
        var start = StartInfo(workspace.Config.Test, workspace.Root, variables, slug, language);

        // A command whose own output is a document (describe --json) keeps the tests' chatter out of it.
        // Both streams come through here either way, so secrets are hidden before they reach the console.
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        using var process = Start(start, $"\"{workspace.Config.Test.Command}\"", "the shell that runs \"test.command\" is not there.");

        var copied = Task.WhenAll(
            CopyAsync(process.StandardOutput, output ?? Console.Out), CopyAsync(process.StandardError, Console.Error));

        await Commands.Render.WaitAsync(process, cancel);

        try
        {
            // The rest of the document arrives just after the exit — but a server the tests started
            // and left running (a webServer, a dev server) holds the pipe open for good.
            await copied.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        }
        catch (TimeoutException)
        {
            // What arrived is what there is; the run itself has ended.
        }

        return process.ExitCode;
    }

    /// <summary>
    /// Starts a test run, or says in Cueline's words why it could not be started: the folder it runs in
    /// is not there, the program is not there (<paramref name="missing"/> says what to do), or what the
    /// system said — never a bare system error.
    /// </summary>
    /// <param name="start">How to start it.</param>
    /// <param name="shown">The run as the message names it, e.g. <c>'dotnet'</c>.</param>
    /// <param name="missing">The sentence for a program that is not there.</param>
    /// <exception cref="RenderException">It could not be started.</exception>
    internal static Process Start(ProcessStartInfo start, string shown, string missing)
    {
        ArgumentNullException.ThrowIfNull(start);

        return ProgramStart.Start(start, ex =>
        {
            var why = start.WorkingDirectory is { Length: > 0 } folder && !Directory.Exists(folder)
                ? $"the folder it runs in, '{folder}', is not there."
                : ProgramStart.IsMissing(ex) ? missing
                : ex?.Message ?? "nothing was started.";

            return ex is null
                ? new RenderException($"{shown} could not be started: {why}")
                : new RenderException($"{shown} could not be started: {why}", ex);
        });
    }

    /// <summary>
    /// Copies a test run's output line by line, with what looks like a secret hidden — a private key,
    /// which spans many lines, as one marker.
    /// </summary>
    internal static async Task CopyAsync(StreamReader from, TextWriter to)
    {
        var hider = new Render.Scan.SecretDetectors.LineByLine();

        while (await from.ReadLineAsync() is { } line)
        {
            if (hider.Next(line) is { } shown)
                await to.WriteLineAsync(shown);
        }
    }
}
