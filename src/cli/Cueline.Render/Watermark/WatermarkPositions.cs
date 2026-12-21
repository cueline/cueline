namespace Cueline.Render;

/// <summary>The nine places a watermark can sit, as <c>"look.watermark.position"</c> names them.</summary>
internal static class WatermarkPositions
{
    /// <summary>Left, or top.</summary>
    public const int Start = 0;

    /// <summary>The middle of the width, or of the height.</summary>
    public const int Middle = 1;

    /// <summary>Right, or bottom.</summary>
    public const int End = 2;

    /// <summary>Every position, row by row.</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "top-left", "top-center", "top-right",
        "middle-left", "center", "middle-right",
        "bottom-left", "bottom-center", "bottom-right",
    ];

    /// <summary>
    /// The column and the row of a position, each <see cref="Start"/>, <see cref="Middle"/> or
    /// <see cref="End"/>. An unknown name stops the cut: a mark quietly put somewhere else is a mark
    /// in front of what the film shows.
    /// </summary>
    public static (int Column, int Row) Parse(string? position)
    {
        var at = Names.ToList().FindIndex(n => string.Equals(n, position?.Trim(), StringComparison.OrdinalIgnoreCase));

        if (at < 0)
            throw new RenderException(
                $"\"look.watermark.position\" is \"{position}\"; it can be {string.Join(", ", Names.Select(n => $"\"{n}\""))}.");

        return (at % 3, at / 3);
    }

    /// <summary>How text in a mark at this position lines up: left, center or right.</summary>
    public static string TextAlign(string? position) => Parse(position).Column switch
    {
        Start => "left",
        Middle => "center",
        _ => "right",
    };
}
