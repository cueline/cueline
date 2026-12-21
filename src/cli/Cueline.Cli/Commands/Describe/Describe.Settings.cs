using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

internal static partial class Describe
{
    /// <summary>
    /// The project's settings as the films are made with them: every default filled in, the folders
    /// absolute, <c>"project"</c> as written, and each line's settings with the line laid over the file.
    /// </summary>
    private static JsonObject Config(Workspace workspace)
    {
        var config = Settings(workspace.Config, ProjectPaths.For(workspace.Root, workspace.Config));
        var lines = new JsonObject();

        foreach (var name in workspace.Config.Lines.Keys.Order(StringComparer.Ordinal))
        {
            var line = workspace.ConfigFor(new ConfigScope(name));
            var resolved = Settings(line, ProjectPaths.For(workspace.Root, line));

            resolved.Remove("lines");
            lines[name] = resolved;
        }

        config["lines"] = lines;

        return config;
    }

    /// <summary>One set of settings, written as <c>cueline.json</c> is, with <c>"paths"</c> made absolute.</summary>
    private static JsonObject Settings(ProjectConfig config, ProjectPaths paths)
    {
        var written = JsonSerializer.SerializeToNode(config, Writing)!.AsObject();

        written["paths"] = new JsonObject
        {
            ["root"] = paths.Root,
            ["films"] = paths.Films,
            ["film"] = config.Paths.Film ?? FilmFiles.DefaultPattern,
            ["cache"] = paths.Cache,
            ["assets"] = paths.Assets,
            ["scripts"] = paths.Scripts,
            ["speech"] = paths.Speech,
        };
        written["cacheDirectory"] = paths.Speech;

        // Exactly as written, and there whether written or not: the shape is the same for every project.
        written["project"] = config.Project?.DeepClone();

        return written;
    }

    /// <summary>
    /// Whether the story's measuring run — played once unfilmed, at a viewer's pace, for the timings
    /// the recording waits by — is still good: <c>"stale"</c> is true exactly when the next render
    /// would measure again (never measured, nothing measured, or the story changed since). A project
    /// that prepares something costly before every run can ask this instead of reading the working
    /// folder.
    /// </summary>
    internal static JsonObject Measure(Workspace workspace, StepsDocument steps)
    {
        var path = Path.Combine(workspace.ArtifactsFor(steps.Slug), ActionsFile.FileName);

        if (!File.Exists(path))
            return MeasureState(path, exists: false, at: null, "never measured");

        var measured = Json.Read<ActionsDocument>(path);
        var at = File.GetLastWriteTimeUtc(path).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        // The story as the reader makes it now, keyed as the render keys its measurements.
        var now = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            new System.Text.UTF8Encoding(false).GetBytes(Json.ToText(steps)))).ToLowerInvariant();

        var reason = !string.Equals(measured.Story, now, StringComparison.Ordinal)
            ? "the story changed since it was measured"
            : measured.Steps.Count == 0 ? "nothing was measured" : null;

        return MeasureState(path, exists: true, at, reason);
    }

    private static JsonObject MeasureState(string path, bool exists, string? at, string? reason) => new()
    {
        ["exists"] = exists,
        ["path"] = path,
        ["at"] = at,
        ["stale"] = reason is not null,
        ["reason"] = reason,
    };

    private static JsonObject Settings(IReadOnlyDictionary<string, string?>? settings)
    {
        var written = new JsonObject();

        foreach (var (key, value) in (settings ?? new Dictionary<string, string?>()).OrderBy(s => s.Key, StringComparer.Ordinal))
            written[key] = value;

        return written;
    }
}
