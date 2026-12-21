using Cueline.Artifacts;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// How much of the picture a shot shows.
/// <para>
/// A close-up is a shot, not a camera move: the frame is decided when the step starts and held for
/// the whole of it, and changing it is a cut. That is ordinary film grammar, and it is also what
/// makes this arithmetic anybody can check rather than an expression handed to ffmpeg and hoped
/// for — the alternative, a frame that chases the cursor, is both harder to compute and harder to
/// watch.
/// </para>
/// </summary>
/// <param name="X">Left edge, in the recording's own pixels.</param>
/// <param name="Y">Top edge.</param>
/// <param name="Width">How wide.</param>
/// <param name="Height">How tall.</param>
internal readonly record struct Framing(int X, int Y, int Width, int Height)
{
    /// <summary>The box round every mark a step touched, in the recording's pixels.</summary>
    internal static (int Left, int Top, int Right, int Bottom) Bounds(IReadOnlyList<TimelineMarkEntry> marks)
        => (marks.Min(m => m.X), marks.Min(m => m.Y), marks.Max(m => m.X + m.W), marks.Max(m => m.Y + m.H));

    /// <summary>
    /// The frame for one step: everything it touched, with room around it, in the film's own shape.
    /// <para>
    /// Returns <c>null</c> when there is nothing to close in on, or when closing in would show
    /// almost the whole picture anyway. Both are the same answer — leave the shot alone — and
    /// saying it once here means the renderer never produces a crop that is not worth its own
    /// encode.
    /// </para>
    /// </summary>
    /// <param name="marks">The boxes the step touched.</param>
    /// <param name="pictureWidth">How wide the recording is.</param>
    /// <param name="pictureHeight">How tall the recording is.</param>
    public static Framing? For(
        IReadOnlyList<TimelineMarkEntry>? marks,
        int pictureWidth,
        int pictureHeight)
    {
        if (marks is null || marks.Count == 0)
            return null;

        var (left, top, right, bottom) = Bounds(marks);

        // Room around it. A frame drawn tight to a button is a picture of a button; what the viewer
        // needs is the button and enough of what surrounds it to find the same thing themselves.
        var room = Math.Max(MinimumRoom, (int)(Math.Max(right - left, bottom - top) * RoomShare));

        left -= room;
        top -= room;
        right += room;
        bottom += room;

        // Brought to the film's shape before anything else. A crop of a different shape would be
        // stretched back to the film's, and a stretched close-up looks like a fault rather than
        // like emphasis.
        var (width, height) = Fit(right - left, bottom - top, pictureWidth, pictureHeight);

        if (width >= pictureWidth * LeaveAlone || height >= pictureHeight * LeaveAlone)
            return null;

        var x = Clamp(((left + right) / 2) - (width / 2), pictureWidth - width);
        var y = Clamp(((top + bottom) / 2) - (height / 2), pictureHeight - height);

        return new Framing(EvenFloor(x), EvenFloor(y), EvenFloor(width), EvenFloor(height));
    }

    /// <summary>
    /// The smallest box of the picture's shape that holds what was asked for, and never smaller
    /// than the closest the camera is allowed to get.
    /// </summary>
    private static (int Width, int Height) Fit(int wanted, int tall, int pictureWidth, int pictureHeight)
    {
        var width = Math.Max(wanted, tall * pictureWidth / pictureHeight);
        var height = width * pictureHeight / pictureWidth;

        var closest = pictureWidth / Closest;

        if (width >= closest)
            return (Math.Min(width, pictureWidth), Math.Min(height, pictureHeight));

        return (closest, closest * pictureHeight / pictureWidth);
    }

    private static int Clamp(int value, int most) => Math.Max(0, Math.Min(value, most));


    /// <summary>
    /// How much room to leave around what the step touched, as a share of its larger side.
    /// <para>
    /// Modest on purpose. Room is what makes the thing findable, but it is also what stops the
    /// frame being a close-up at all: at nine tenths, two controls half a screen apart already add
    /// up to more than the picture, and every step that touches two things quietly stops closing in.
    /// </para>
    /// </summary>
    private const double RoomShare = 0.35;

    /// <summary>And never less than this, so a tiny control is not framed to a postage stamp.</summary>
    private const int MinimumRoom = 48;

    /// <summary>
    /// The closest the camera gets, as a divisor of the picture's width. Any nearer and a recording
    /// made at ordinary size is being enlarged rather than cropped, which looks like what it is.
    /// </summary>
    private const int Closest = 2;

    /// <summary>
    /// A frame this close to the whole picture is not a close-up. Cutting to it would cost an
    /// encode and a jump for no visible gain.
    /// </summary>
    private const double LeaveAlone = 0.85;
}
