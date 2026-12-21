// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.
namespace Cueline.Artifacts;

/// <summary>How far a setting reaches: whether it may differ from film to film, from line to line, or not at all.</summary>
internal enum SettingReach
{
    /// <summary>May differ for every film: in a line, in a story's <c>[CuelineSetting]</c>, and — when the cut reads it — in a variant.</summary>
    Film,

    /// <summary>May differ between lines, but is the same for every story of one line: <c>meta</c>.</summary>
    Line,

    /// <summary>One value for the whole project: where the cache is, the index, the brand.</summary>
    Project,
}
