namespace Cueline.Artifacts;

/// <summary>
/// What is laid over <c>cueline.json</c> for one film: the line its story belongs to, the story's own
/// <c>[CuelineSetting]</c>s, and the variant being cut.
/// </summary>
/// <param name="Line">The line the story names, or <c>null</c> for the project's default line.</param>
/// <param name="Settings">The story's settings, dotted key to value as the attribute wrote it, or <c>null</c> for none.</param>
/// <param name="Variant">The variant being cut, or <c>null</c> for the film itself.</param>
internal sealed record ConfigScope(
    string? Line = null,
    IReadOnlyDictionary<string, string?>? Settings = null,
    string? Variant = null)
{
    /// <summary>Nothing laid over the file, beyond the default line when the project has one.</summary>
    public static ConfigScope None { get; } = new();

    /// <summary>What this scope is, for a message: <c>line "admin", 2 setting(s) and variant "short"</c>.</summary>
    public string Describe()
    {
        var parts = new List<string>
        {
            Line is null ? "the default line" : $"line \"{Line}\""
        };

        if (Settings is { Count: > 0 })
            parts.Add($"{Settings.Count} [CuelineSetting](s)");

        if (Variant is not null)
            parts.Add($"variant \"{Variant}\"");

        return string.Join(", ", parts);
    }
}
