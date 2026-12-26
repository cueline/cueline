using System.Text.Json;
using System.Text.RegularExpressions;

using Cueline.Cli.Commands;
using Cueline.Render.Scan;

using ModelContextProtocol;

namespace Cueline.Cli.Mcp;

internal sealed partial class CuelineTools
{
    /// <summary>
    /// <see cref="Source"/> for a render that may build: a project never built yet — one just made,
    /// with its one project file — is built first, so its first render does not stop at "build it first".
    /// </summary>
    private async Task<(string? Dll, string? ProjectFile)> SourceBuiltAsync(string? assembly, bool build, CancellationToken cancellation)
    {
        try
        {
            return Source(assembly);
        }
        catch (McpException) when (build && assembly is null && !Project.IsContract && Project.ProjectFiles().Take(2).Count() == 1)
        {
            var built = await ChildProcess.RunAsync(
                new ChildLauncher("dotnet", []),
                ["build", Project.ProjectFiles().Single(), "--nologo", "-v:q", "-clp:NoSummary", "-nodeReuse:false"],
                Project.Root, Building, line: null, cancellation);

            if (!built.Succeeded)
                throw new McpException($"The project did not build: {Error(built)}");

            return Source(assembly);
        }
    }

    /// <summary>
    /// The built assembly to read and its project file — or neither, in a project whose stories are
    /// played through <c>"test.command"</c>, where the tests are asked instead.
    /// </summary>
    private (string? Dll, string? ProjectFile) Source(string? assembly)
        => Project.IsContract && assembly is null ? (null, null) : Project.Assembly(assembly);

    /// <summary>
    /// The stories, read by <c>cueline stories --json</c> in a child process — from the assembly, or, with
    /// none, from the tests on a listing run and a describing run per story — with their source files.
    /// </summary>
    private async Task<IReadOnlyList<StoryEntry>> StoriesAsync(string? dll, CancellationToken cancellation)
    {
        var from = dll ?? Project.Root;
        var run = await ChildProcess.RunAsync(
            cueline, dll is null ? ["stories", "--json"] : ["stories", dll, "--json"], Project.Root, dll is null ? Building : Quick, null, cancellation);

        if (!run.Succeeded)
            throw new McpException($"The stories could not be read from '{from}': {Error(run)}");

        List<ListedStory> listed;

        try
        {
            listed = JsonSerializer.Deserialize<List<ListedStory>>(run.Standard, Listing) ?? [];
        }
        catch (JsonException ex)
        {
            throw new McpException($"The stories of '{from}' could not be read: {ex.Message} {run.Tail(20)}", ex);
        }

        return [.. listed.Select(s => new StoryEntry(
            s.Slug, s.Type, s.Titles, s.Languages, s.PerLanguage, s.Steps, s.Chapters,
            s.Class is null ? Project.DeclaringStory(s.Slug) : Project.Declaring(s.Class, s.Type)))];
    }

    /// <summary>
    /// The configuration and framework an assembly was built for, read from where it lies —
    /// <c>bin/&lt;configuration&gt;/&lt;framework&gt;/</c> — so the build before a render remakes that
    /// assembly and not a Debug build beside it. Nothing when the folder says neither.
    /// </summary>
    internal static IReadOnlyList<string> BuildOptionsFor(string dll)
    {
        var framework = Path.GetDirectoryName(dll);
        var configuration = framework is null ? null : Path.GetDirectoryName(framework);
        var bin = configuration is null ? null : Path.GetDirectoryName(configuration);

        if (framework is null || configuration is null || bin is null
            || !Path.GetFileName(bin).Equals("bin", StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(framework).StartsWith("net", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        return ["-c", Path.GetFileName(configuration), "-f", Path.GetFileName(framework)];
    }

    /// <summary>The compiler's errors, once each: the agent fixes these before anything can play.</summary>
    internal static IReadOnlyList<string> BuildErrors(ChildResult built)
        => [.. built.Output.Split('\n')
            .Select(l => l.Trim())
            .Where(l => CompilerError().IsMatch(l))
            .Select(l => Regex.Replace(l, @"\s*\[[^\]]+\.csproj[^\]]*\]$", string.Empty))
            .Distinct(StringComparer.Ordinal)
            .Take(30)
            .Select(SecretDetectors.Hide)];

    /// <summary>The sentence the command ended with — Cueline says what went wrong in one line beginning "cueline:".</summary>
    internal static string Error(ChildResult run)
    {
        if (run.TimedOut)
            return "The command ran past its time limit and was stopped.";

        var said = run.Output.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("cueline:", StringComparison.Ordinal)).ToList();

        return said.Count > 0 ? SecretDetectors.Hide(string.Join(' ', said)) : run.Tail(10);
    }

    [GeneratedRegex(@"(?:^|\s|\))(?:error|fatal error) [A-Z]+\d+\s*:")]
    private static partial Regex CompilerError();
}
