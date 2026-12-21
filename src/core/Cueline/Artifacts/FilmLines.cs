using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

/// <summary>
/// Which line of films a story belongs to: <c>"lines"</c> in <c>cueline.json</c> and
/// <c>[CuelineStory(Line = "...")]</c> on the story.
/// <para>
/// A story that names a line is in it, and a line that does not exist is an error. A story that names
/// none is in the line marked <c>"default": true</c> — or, when no line is, in no line at all: the
/// file as it stands, which is also what every story of a project without <c>"lines"</c> gets.
/// Two lines marked default is an error, because which one a story falls into would be a guess.
/// </para>
/// </summary>
internal static class FilmLines
{
    /// <summary>The name of the line a story is in, or <c>null</c> for none: <c>cueline.json</c> as it stands.</summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="line">The line the story names, or <c>null</c> when it names none.</param>
    /// <exception cref="ProjectConfigException">The story names a line there is not, or two lines are marked default.</exception>
    public static string? Resolve(ProjectConfig config, string? line)
    {
        ArgumentNullException.ThrowIfNull(config);

        return Resolve(config.Lines, line);
    }

    /// <inheritdoc cref="Resolve(ProjectConfig, string?)"/>
    /// <param name="lines">The project's lines, by name.</param>
    /// <param name="line">The line the story names, or <c>null</c> when it names none.</param>
    public static string? Resolve(IReadOnlyDictionary<string, JsonObject> lines, string? line)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (string.IsNullOrWhiteSpace(line))
            return Default(lines);

        return lines.ContainsKey(line)
            ? line
            : throw new ProjectConfigException(ConfigLayers.Unknown("line", line, lines.Keys, "lines"));
    }

    /// <summary>The line marked <c>"default": true</c>, or <c>null</c> when none is.</summary>
    /// <exception cref="ProjectConfigException">More than one is.</exception>
    public static string? Default(ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return Default(config.Lines);
    }

    /// <inheritdoc cref="Default(ProjectConfig)"/>
    public static string? Default(IReadOnlyDictionary<string, JsonObject> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var marked = lines.Where(l => IsDefault(l.Value)).Select(l => l.Key).Order(StringComparer.Ordinal).ToList();

        return marked.Count switch
        {
            0 => null,
            1 => marked[0],
            _ => throw new ProjectConfigException(
                $"Lines {string.Join(" and ", marked.Select(m => $"\"{m}\""))} are all marked \"default\": true in cueline.json. " +
                "A story that names no line goes into one of them; mark only that one."),
        };
    }

    /// <summary>Whether a line is marked <c>"default": true</c>.</summary>
    public static bool IsDefault(JsonObject line)
    {
        ArgumentNullException.ThrowIfNull(line);

        foreach (var (name, value) in line)
        {
            if (string.Equals(name, ConfigLayers.DefaultKey, StringComparison.OrdinalIgnoreCase))
                return value?.GetValueKind() == JsonValueKind.True;
        }

        return false;
    }
}
