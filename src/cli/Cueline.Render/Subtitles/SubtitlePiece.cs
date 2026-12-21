namespace Cueline.Render;

/// <summary>One subtitle short enough to read at a glance: when it shows, until when, and what it says.</summary>
internal sealed record SubtitlePiece(int AtMs, int EndMs, string Text)
{
    /// <summary>
    /// The words of <see cref="Text"/>, each with when it is said in the finished film — or <c>null</c>
    /// unless the subtitles follow the narrator word by word.
    /// </summary>
    public IReadOnlyList<Cueline.Artifacts.VoiceWord>? Words { get; init; }
}
