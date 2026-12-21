namespace Cueline;

/// <summary>Reads a <see cref="FrameGuardMode"/> from the project configuration.</summary>
public static class FrameGuards
{
    /// <summary>What a project gets when it says nothing.</summary>
    public const FrameGuardMode Default = FrameGuardMode.Fail;

    /// <summary>
    /// The mode named in <c>cueline.json</c>, or the default when it names none. A name that is not
    /// one of the three stops the run: a typo here would otherwise switch the guard off unnoticed.
    /// </summary>
    public static FrameGuardMode Parse(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Default;

        return name.Trim().ToLowerInvariant() switch
        {
            "fail" => FrameGuardMode.Fail,
            "warn" => FrameGuardMode.Warn,
            "off" => FrameGuardMode.Off,
            _ => throw new CuelineException(
                $"\"desktop.frameGuard\" is '{name}' in cueline.json; it can be \"fail\", \"warn\" or \"off\"."),
        };
    }
}
