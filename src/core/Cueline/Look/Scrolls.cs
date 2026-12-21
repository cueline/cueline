namespace Cueline;

/// <summary>Reads a <see cref="Scroll"/> from the project configuration.</summary>
public static class Scrolls
{
    /// <summary>What a project gets when it says nothing.</summary>
    public const Scroll Default = Scroll.WhenNeeded;

    /// <summary>
    /// The behaviour named in <c>cueline.json</c> (<c>"look": { "scroll": "center" }</c>), or the
    /// default when it names none. An unknown name stops the run.
    /// </summary>
    public static Scroll Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Default;

        return name.Trim().ToLowerInvariant() switch
        {
            "when-needed" => Scroll.WhenNeeded,
            "center" => Scroll.Center,
            _ => throw new CuelineException(
                $"\"look.scroll\" is '{name}', which is not a behaviour Cueline knows. Use " +
                "\"when-needed\" or \"center\"."),
        };
    }

    /// <summary>The name used in the configuration and by the browser script.</summary>
    public static string Name(this Scroll scroll) => scroll == Scroll.Center ? "center" : "when-needed";
}
