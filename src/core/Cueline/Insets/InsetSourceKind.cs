namespace Cueline;

/// <summary>What an inset shows. See <see cref="InsetSource"/>.</summary>
public enum InsetSourceKind
{
    /// <summary>A picture from a file: a slide, a diagram, a screenshot made beforehand.</summary>
    Image,

    /// <summary>A short video from a file, looped for as long as the step lasts.</summary>
    Video,

    /// <summary>A picture taken during the run itself — of a page, an element, a window.</summary>
    Capture,
}
