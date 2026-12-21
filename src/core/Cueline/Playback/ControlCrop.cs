namespace Cueline;

/// <summary>
/// Where a step's control is in its still picture, with some room round it — for a still taken during
/// the run, in the picture's own pixels.
/// <para>
/// The same rule the film plan crops a film's still by: the box of everything the step touched, a
/// quarter of its larger side as room (and never less than <see cref="MinRoom"/> pixels), kept inside
/// the picture, and no crop at all when it would be most of the screen anyway — a "control" the size
/// of the picture is the picture, and two copies of it help nobody.
/// </para>
/// </summary>
internal static class ControlCrop
{
    /// <summary>Room round the control, as a share of its larger side.</summary>
    public const double RoomShare = 0.25;

    /// <summary>And never less than this many pixels, so a tiny control is not cut to its own edge.</summary>
    public const int MinRoom = 24;

    /// <summary>A crop this close to the whole picture, along both sides, is the whole picture.</summary>
    public const double WholeScreen = 0.8;

    /// <summary>
    /// The crop, or <c>null</c> when the step touched nothing or what it touched is most of the screen.
    /// </summary>
    /// <param name="marks">The boxes the step touched.</param>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">The picture's height.</param>
    public static Mark? For(IReadOnlyList<Mark> marks, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(marks);

        if (marks.Count == 0 || width <= 0 || height <= 0)
            return null;

        var left = marks.Min(m => m.X);
        var top = marks.Min(m => m.Y);
        var right = marks.Max(m => m.X + m.Width);
        var bottom = marks.Max(m => m.Y + m.Height);
        var room = Math.Max(MinRoom, (int)(Math.Max(right - left, bottom - top) * RoomShare));

        var x = Math.Clamp(left - room, 0, width);
        var y = Math.Clamp(top - room, 0, height);
        var w = Math.Clamp(right + room, 0, width) - x;
        var h = Math.Clamp(bottom + room, 0, height) - y;

        if (w <= 0 || h <= 0 || (w >= width * WholeScreen && h >= height * WholeScreen))
            return null;

        return new Mark(x, y, w, h);
    }
}
