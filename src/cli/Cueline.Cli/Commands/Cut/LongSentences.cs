using System.Globalization;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// The steps whose narration runs long over a single picture — said by the render, where somebody is
/// about to watch the film.
/// <para>
/// A step changes the screen once. A sentence that keeps going after that names things the viewer
/// either saw long ago or does not see at all, and a still screen under a quarter of a minute of
/// speech reads as a slide read aloud. The fix is in the story, not the timing: split the sentence
/// over two steps, or bring the next thing on screen on a word with <c>[[at:…]]</c>.
/// </para>
/// </summary>
internal static class LongSentences
{
    /// <summary>How long one picture may be talked over before the render says so.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    /// <summary>One warning per step, ready to print; none when every step is short enough.</summary>
    public static IReadOnlyList<string> Warnings(StepsDocument steps, VoiceDocument? voice, StorySlug slug, Language language)
    {
        ArgumentNullException.ThrowIfNull(steps);

        if (voice is null || !voice.Languages.TryGetValue(language, out var spoken))
            return [];

        // A clip plays a video of its own, so its picture moves whatever is said over it.
        var clips = steps.Steps
            .Where(s => s.N is not null && s.Kind == "clip")
            .Select(s => s.N!.Value)
            .ToHashSet();

        return [.. spoken.Steps
            .Where(s => TimeSpan.FromMilliseconds(s.Ms) > Limit && s.Marks is not { Count: > 0 } && !clips.Contains(s.N))
            .Select(s => string.Create(
                CultureInfo.InvariantCulture,
                $"WARNING: {slug} {language}: step {s.N} talks for {s.Ms / 1000.0:0.#} s over one picture. Split the sentence over two steps, or bring the next thing on screen on a word with [[at:…]]."))];
    }
}
