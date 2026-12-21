using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

internal static partial class Cut
{
    // Kept where the clip tests, which may not change without the owner's consent, call it.

    /// <inheritdoc cref="CutClips.LanguageClipsAsync"/>
    internal static Task<(IReadOnlyDictionary<int, string> Files, IReadOnlyDictionary<int, int> Lengths)> LanguageClipsAsync(
        StepsDocument steps, ProjectPaths paths, string language, IReadOnlyDictionary<int, string> files, IReadOnlyDictionary<int, int> lengths)
        => CutClips.LanguageClipsAsync(steps, paths, language, files, lengths);
}
