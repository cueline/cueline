namespace Cueline.Render;

/// <summary>
/// Where a watermark goes while a step's target lies under it (<c>"look.watermark.dodge"</c>).
/// </summary>
internal static class WatermarkDodge
{
    /// <summary>A stretch of the film, in the plan's milliseconds, during which the mark sits elsewhere.</summary>
    /// <param name="FromMs">When the step begins.</param>
    /// <param name="ToMs">When the next one does.</param>
    /// <param name="Position">Where the mark goes meanwhile.</param>
    public readonly record struct Move(int FromMs, int ToMs, string Position);

    /// <summary>
    /// The stretches during which the mark at <paramref name="position"/> would cover something a step
    /// touches, each with the first place that covers nothing of that step: the other side of the
    /// same edge, then the other edge, then the opposite corner. A step every place would cover keeps
    /// the mark where it is — moving it would hide something else.
    /// </summary>
    public static IReadOnlyList<Move> Moves(
        string position, int marginPx, int markWidth, int markHeight, int filmWidth, int filmHeight,
        IReadOnlyList<CameraTarget> targets, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(targets);

        var moves = new List<Move>();
        var (column, row) = WatermarkPositions.Parse(position);
        var frame = new WatermarkFrame(marginPx, markWidth, markHeight, filmWidth, filmHeight);

        for (var i = 0; i < targets.Count; i++)
        {
            var target = targets[i];
            var until = i + 1 < targets.Count ? targets[i + 1].AtMs : durationMs;

            if (until <= target.AtMs || target.Boxes.Count == 0 || !frame.Covers(target.Boxes, column, row))
                continue;

            foreach (var (c, r) in new[] { (2 - column, row), (column, 2 - row), (2 - column, 2 - row) })
            {
                if (!frame.Covers(target.Boxes, c, r))
                {
                    moves.Add(new Move(target.AtMs, until, WatermarkPositions.Names[(r * 3) + c]));
                    break;
                }
            }
        }

        return moves;
    }
}
