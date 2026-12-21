namespace Cueline;

/// <summary>Reads an <see cref="ActionTiming"/> from the project configuration.</summary>
public static class ActionTimings
{
    /// <summary>What a project gets when it says nothing.</summary>
    public const ActionTiming Default = ActionTiming.Auto;

    /// <summary>
    /// The timing named in <c>cueline.json</c> (<c>"look": { "timing": "show-first" }</c>), or the
    /// default when it names none. A name Cueline does not know stops the run: a typo here would
    /// otherwise time a whole story in a way nobody chose.
    /// </summary>
    public static ActionTiming Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Default;

        return name.Trim().ToLowerInvariant() switch
        {
            "auto" => ActionTiming.Auto,
            "show-first" => ActionTiming.ShowFirst,
            "act-last" => ActionTiming.ActLast,
            _ => throw new CuelineException(
                $"\"look.timing\" is '{name}', which is not a timing Cueline knows. Use \"auto\", " +
                "\"show-first\" or \"act-last\"."),
        };
    }
}
