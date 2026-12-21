namespace Cueline;

/// <summary>Reads a <see cref="Highlight"/> from the project configuration.</summary>
public static class Highlights
{
    /// <summary>What a project gets when it says nothing.</summary>
    public const Highlight Default = Highlight.Dim;

    /// <summary>
    /// The style named in <c>cueline.json</c> (<c>"look": { "highlight": "outline" }</c>), or the
    /// default when it names none. A name that is not one of the three stops the run: a typo here
    /// would otherwise film a whole story in a style nobody chose.
    /// </summary>
    public static Highlight Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Default;

        return name.Trim().ToLowerInvariant() switch
        {
            "dim" => Highlight.Dim,
            "outline" => Highlight.Outline,
            "none" => Highlight.None,
            _ => throw new CuelineException(
                $"\"look.highlight\" is '{name}', which is not a style Cueline knows. Use \"dim\", " +
                "\"outline\" or \"none\"."),
        };
    }

    /// <summary>The name the browser script knows the style by.</summary>
    internal static string Name(this Highlight highlight) => highlight switch
    {
        Highlight.Outline => "outline",
        Highlight.None => "none",
        _ => "dim",
    };
}
