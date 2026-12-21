using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>One more section of the index: <c>{ "title": { "en": "Manuals" }, "folder": "docs/pdf", "files": ["*.pdf"] }</c>.</summary>
internal sealed record IndexExtraEntry
{
    /// <summary>The section's heading, per language.</summary>
    public Dictionary<string, string> Title { get; init; } = [];

    /// <summary>The folder the files are in, relative to the project or absolute.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>
    /// Which files of it, as names or wildcards — one written as a string, or a list; every file when
    /// empty.
    /// </summary>
    [JsonConverter(typeof(OneOrManyConverter))]
    public string[] Files { get; init; } = [];

    /// <summary>
    /// What is wrong with one of <see cref="Files"/>, or <c>null</c> when nothing is: it is a file's
    /// name or a wildcard in <see cref="Folder"/>, so it holds no folder, no <c>..</c> and no character
    /// a file name cannot have but <c>*</c> and <c>?</c>.
    /// </summary>
    /// <param name="pattern">The name or wildcard, as written.</param>
    /// <param name="key">Where it was written, for the message: <c>index.extra</c> or <c>lines.x.index.extra</c>.</param>
    public static string? FilesProblem(string? pattern, string key = "index.extra")
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return null;

        var invalid = Path.GetInvalidFileNameChars().Where(c => c is not '*' and not '?').Append('/').Append('\\');

        return pattern.Contains("..", StringComparison.Ordinal) || pattern.IndexOfAny([.. invalid]) >= 0
            ? $"cueline.json: \"{key}\" lists the files \"{pattern}\", which is not a file's name or a wildcard such as \"*.pdf\". " +
              "Name the folder in \"folder\" and only the files in \"files\"."
            : null;
    }
}
