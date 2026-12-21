using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>Reading positions and colours as <c>cueline.json</c> and <c>steps.json</c> write them.</summary>
internal static class InsetPlaces
{
    /// <summary>Every position an inset can be given.</summary>
    public static readonly IReadOnlyList<string> Names = ["top-right", "top-left", "bottom-right", "bottom-left", "left", "right"];

    /// <summary>Whether a position is a side panel rather than a corner.</summary>
    public static bool IsSide(string position) => Parse(position) is InsetPlace.Left or InsetPlace.Right;

    internal static InsetPlace Parse(string position) => position?.Trim().ToLowerInvariant() switch
    {
        "top-right" => InsetPlace.TopRight,
        "top-left" => InsetPlace.TopLeft,
        "bottom-right" => InsetPlace.BottomRight,
        "bottom-left" => InsetPlace.BottomLeft,
        "left" => InsetPlace.Left,
        "right" => InsetPlace.Right,
        _ => throw new RenderException(
            $"An inset's position is \"{position}\"; it can be {string.Join(", ", Names.Select(n => $"\"{n}\""))}."),
    };

    /// <summary>
    /// The six hex digits of a <c>#rrggbb</c> or <c>#rgb</c> colour. Anything else stops the cut with
    /// the setting named — ffmpeg's own complaint about a colour does not say which one.
    /// </summary>
    public static string Hex(string color)
        => HexColor.Digits(color ?? string.Empty)
            ?? throw new RenderException($"\"{color}\" is not a colour an inset can be drawn in. Write it as #rrggbb or #rgb.");
}
