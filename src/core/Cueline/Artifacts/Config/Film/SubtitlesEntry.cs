namespace Cueline.Artifacts;

/// <summary>
/// The subtitles written beside every film: <c>"subtitles": { "wordByWord": true }</c>.
/// <para>
/// The <c>.vtt</c> and <c>.srt</c> files are always written. Word by word, the WebVTT file says when
/// each word of a subtitle is said — timestamps inside the line, which a browser shows by colouring
/// the words not yet said — and the subtitles burned into the vertical and square versions fill in
/// word by word as the narrator says them. SubRip has no way to say it, and its file stays as it was.
/// </para>
/// </summary>
internal sealed record SubtitlesEntry
{
    /// <summary>Whether subtitles follow the narrator word by word. Off unless turned on.</summary>
    public bool WordByWord { get; init; }
}
