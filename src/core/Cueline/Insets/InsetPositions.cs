namespace Cueline;

/// <summary>How an <see cref="InsetPosition"/> is written in the files the renderer reads.</summary>
internal static class InsetPositions
{
    /// <summary>The name a position has in <c>steps.json</c> and <c>cueline.json</c>.</summary>
    public static string Name(InsetPosition position) => position switch
    {
        InsetPosition.TopRight => "top-right",
        InsetPosition.TopLeft => "top-left",
        InsetPosition.BottomRight => "bottom-right",
        InsetPosition.BottomLeft => "bottom-left",
        InsetPosition.Left => "left",
        InsetPosition.Right => "right",
        _ => throw new CuelineException($"Unknown inset position '{position}'."),
    };
}
