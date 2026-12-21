// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0): the build-time
// analyzer and the command line say the same thing about a setting because they run the same code.
// Keep it to what netstandard2.0 has.
namespace Cueline.Artifacts;

/// <summary>
/// One key of <c>cueline.json</c> as a story's <c>[CuelineSetting]</c> sees it: its dotted path (a
/// map's own keys written <c>*</c>), how its value is read, and how far it reaches.
/// </summary>
/// <param name="path">The dotted path, in the case the file is written in.</param>
/// <param name="kind">How a value written as text is read.</param>
/// <param name="reach">How far it reaches.</param>
internal sealed class SettingKey(string path, SettingKind kind, SettingReach reach)
{
    /// <summary>The dotted path; a map's own keys are <c>*</c>.</summary>
    public string Path { get; } = path;

    /// <summary>How a value written as text is read.</summary>
    public SettingKind Kind { get; } = kind;

    /// <summary>How far it reaches.</summary>
    public SettingReach Reach { get; } = reach;

    /// <summary>Whether a story's <c>[CuelineSetting]</c> may set it.</summary>
    public bool PerStory => Reach == SettingReach.Film;

    /// <summary>Whether a line may change it.</summary>
    public bool PerLine => Reach != SettingReach.Project;
}
