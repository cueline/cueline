namespace Cueline;

/// <summary>
/// What a position in a story actually is. Four kinds, because the pipeline treats them in three
/// genuinely different ways — not because it is nice to label things.
/// </summary>
public enum StepKind
{
    /// <summary>Does something on screen. Takes a step number, gets narrated, gets timed.</summary>
    Action,

    /// <summary>
    /// Does nothing on screen. Takes a step number and gets narrated, so the viewer stays on
    /// a still frame while a sentence explains what they are looking at.
    /// </summary>
    Still,

    /// <summary>
    /// Does something the viewer has no reason to watch: cleanup, waiting for a directory to
    /// replicate, resetting a fixture. Takes no step number, carries no narration, and its
    /// duration is cut out of the finished video.
    /// </summary>
    OffCamera,

    /// <summary>
    /// Plays a video file full-frame instead of the recording: an animation, an intro, a board.
    /// Takes a step number and gets narrated like a still, but its picture comes from the file, not
    /// from the screen. Takes no time in the recording; the renderer splices the clip in.
    /// </summary>
    Clip,
}
