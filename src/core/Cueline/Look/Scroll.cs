namespace Cueline;

/// <summary>
/// When the page travels to the target of a step.
/// <para>
/// Like <see cref="Highlight"/>, a matter of taste and of cost, and chosen when a project is made
/// (<c>"look": { "scroll": ... }</c>). A page that scrolls moves the whole picture, so how often it
/// does is also a large part of how big the finished film is.
/// </para>
/// </summary>
public enum Scroll
{
    /// <summary>
    /// Only when the target is not on screen; then it is brought to the middle. A target that can
    /// already be seen is reached by the cursor alone and the picture stays still.
    /// </summary>
    WhenNeeded,

    /// <summary>
    /// Always to the middle, even when the target is already in view. Steadier framing — nothing is
    /// ever clicked at the very edge — at the price of the page moving on almost every step.
    /// </summary>
    Center,
}
