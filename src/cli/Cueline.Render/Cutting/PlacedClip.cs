using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// One spoken paragraph: which step it belongs to, its audio, where it lands in the finished film,
/// and its words. The step number travels with it so that subtitles and the written page need
/// nothing but this plan.
/// </summary>
internal sealed record PlacedClip(int N, string File, int AtMs, int Ms, string Text)
{
    /// <summary>
    /// The words of <see cref="Text"/>, each with when it is said from the start of the clip — or
    /// <c>null</c> unless the subtitles follow the narrator word by word (<c>"subtitles": { "wordByWord": true }</c>).
    /// </summary>
    public IReadOnlyList<VoiceWord>? Words { get; init; }
}
