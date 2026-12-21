namespace Cueline;

/// <summary>
/// Where an inset sits on the film.
/// <para>
/// The four corners for a small picture beside the action, and the two sides for a larger one — a
/// panel down the left or the right edge, centred top to bottom, for a picture that needs to be
/// read rather than glanced at.
/// </para>
/// </summary>
public enum InsetPosition
{
    /// <summary>The top-right corner — the default, because that is where the eye goes second.</summary>
    TopRight,

    /// <summary>The top-left corner.</summary>
    TopLeft,

    /// <summary>The bottom-right corner.</summary>
    BottomRight,

    /// <summary>The bottom-left corner.</summary>
    BottomLeft,

    /// <summary>A panel down the left edge, centred top to bottom.</summary>
    Left,

    /// <summary>A panel down the right edge, centred top to bottom.</summary>
    Right,
}
