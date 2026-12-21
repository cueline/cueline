namespace Cueline;

/// <summary>
/// How the thing a step is about to touch is shown to the viewer.
/// <para>
/// A matter of taste and of cost, so it is the project's choice rather than Cueline's. The three
/// differ in how much of the picture changes when a step begins — which is also what decides how
/// large the finished film is, because a video encoder pays for every pixel that moves.
/// </para>
/// </summary>
public enum Highlight
{
    /// <summary>
    /// The rest of the screen darkens and the light glides to the target. The strongest pointer of
    /// the three, and the most expensive to encode: every fade changes the whole frame.
    /// </summary>
    Dim,

    /// <summary>
    /// A red frame appears around the target, holds for a moment and fades. Only the frame changes,
    /// so the rest of the picture stays still and costs almost nothing.
    /// </summary>
    Outline,

    /// <summary>Only the cursor. The page still travels to the target; nothing is drawn around it.</summary>
    None,
}
