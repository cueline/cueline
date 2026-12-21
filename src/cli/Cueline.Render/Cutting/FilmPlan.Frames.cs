using Cueline.Artifacts;

namespace Cueline.Render;

internal sealed partial record FilmPlan
{
    /// <summary>
    /// A moment worth a still picture for each step: shortly after its action finished.
    /// <para>
    /// Not the end of the step. By then the narrator may still be talking and the next step already
    /// moving, and the picture comes out showing one step's result beside the next step's cursor.
    /// The moment the action finished is recorded for exactly this, so there is nothing to guess.
    /// </para>
    /// </summary>
    private static List<StepFrame> Frame(
        IReadOnlyList<TakenStep> kept,
        StepsDocument story,
        Clock clock,
        IReadOnlyList<FilmSegment> segments,
        int pictureWidth,
        int pictureHeight)
    {
        var frames = new List<StepFrame>();

        foreach (var (take, step) in kept)
        {
            // A clip's picture is the clip, so the moment worth a still is halfway through it — past
            // any fade in, short of any fade out.
            if (clock.Clip(step.N) is { } clip)
            {
                frames.Add(new StepFrame(step.N, clip.AtMs + (clip.Ms / 2)));
                continue;
            }

            // A step that asked to be held said the screen was still moving when the words ran out,
            // so the settled moment is on the far side of the hold. Without this the picture shows
            // the animation halfway through — precisely what the hold exists to let the viewer see
            // the end of.
            var held = story.Steps.FirstOrDefault(s => s.N == step.N)?.HoldMs ?? 0;

            // Kept a couple of frames clear of the step's end, not a single millisecond. A moment is
            // turned into a frame number downstream, and a moment one millisecond inside the step
            // rounds to the frame on the boundary — which belongs to the next shot. A desktop
            // example showed it exactly: the close-up step's still picture came out wide, while its
            // control crop had been worked out against the close-up, so the crop landed nowhere near
            // the key.
            var latest = Math.Max(step.ActionEndMs, step.EndMs - FrameRoomMs);
            var settled = Math.Min(step.ActionEndMs + held + SettleMs, latest);

            if (clock.At(take, settled) is { } at)
                frames.Add(new StepFrame(step.N, at, Control(step, take, settled, segments, pictureWidth, pictureHeight)));
        }

        return frames;
    }

    /// <summary>
    /// Where in the still picture the thing the step acted on is, as a share of the frame.
    /// <para>
    /// A written instruction wants two pictures of a step: the screen, so the reader knows where
    /// they are, and the control on its own, so they know what to look for. The second is a crop of
    /// the first and needs no extra render — the boxes were written down when the step ran.
    /// </para>
    /// <para>
    /// Shares of the frame rather than pixels, because the frame's size is the cutter's business
    /// and this is the plan's. A fraction survives any output size and any close-up.
    /// </para>
    /// <para>
    /// <c>null</c> when the step touched nothing, or when what it touched fills the screen anyway —
    /// a "control" the size of the picture is the picture, and two copies of it help nobody.
    /// </para>
    /// </summary>
    private static ControlBox? Control(
        TimelineStepEntry step,
        int take,
        int atMs,
        IReadOnlyList<FilmSegment> segments,
        int pictureWidth,
        int pictureHeight)
    {
        if (step.Marks is not { Count: > 0 } marks || pictureWidth <= 0 || pictureHeight <= 0)
            return null;

        // Measured against what is actually on screen at that moment: the close-up, when the step
        // is seen in one, and the whole picture otherwise. Against the whole picture regardless,
        // a control inside a close-up would come out at a fraction of its real place.
        var shot = segments
            .FirstOrDefault(s => s.Clip is null && s.Take == take && atMs >= s.FromMs && atMs < s.ToMs)?.Shot
            ?? new Framing(0, 0, pictureWidth, pictureHeight);

        var (left, top, right, bottom) = Framing.Bounds(marks);

        // A little room, for the same reason a close-up leaves some: a picture cropped to the
        // border of a button is a picture of a button, not of where to find one.
        var room = Math.Max(ControlRoom, (int)((Math.Max(right - left, bottom - top)) * ControlRoomShare));

        var x = (left - room - shot.X) / (double)shot.Width;
        var y = (top - room - shot.Y) / (double)shot.Height;
        var width = (right - left + (room * 2)) / (double)shot.Width;
        var height = (bottom - top + (room * 2)) / (double)shot.Height;

        x = Math.Clamp(x, 0, 1);
        y = Math.Clamp(y, 0, 1);
        width = Math.Clamp(width, 0, 1 - x);
        height = Math.Clamp(height, 0, 1 - y);

        if (width <= 0 || height <= 0 || (width >= WholeScreen && height >= WholeScreen))
            return null;

        return new ControlBox(x, y, width, height);
    }

    /// <summary>Room around the control, as a share of its larger side.</summary>
    private const double ControlRoomShare = 0.25;

    /// <summary>And never less than this many pixels, so a tiny control is not cut to its own edge.</summary>
    private const int ControlRoom = 24;

    /// <summary>A crop this close to the whole frame is the whole frame.</summary>
    private const double WholeScreen = 0.8;

    /// <summary>
    /// A breath after the action, so the picture is not caught mid-animation.
    /// <para>
    /// This is slack for <b>the recorder</b>, not for the page. A step ends when its page object
    /// says the screen shows what the step did, so the browser's own document is already right by
    /// then — but the frame the screencast wrote down at that instant can still be the previous
    /// paint, and the still picture is pulled out of the film by timestamp.
    /// </para>
    /// <para>
    /// Measured rather than chosen. At 150 ms a Polish example came out showing search
    /// suggestions from two keystrokes earlier, with the correct ones already in the document; the
    /// English one, whose suggestions had arrived a moment sooner, was right. Everything here is
    /// clamped inside the step, so a longer breath can never reach into the next one.
    /// </para>
    /// </summary>
    private const int SettleMs = 300;

    /// <summary>
    /// How far before the end of a step a still picture must stay. Two frames at thirty a second,
    /// which is enough for the rounding to land on the right side of a shot's edge.
    /// </summary>
    private const int FrameRoomMs = 66;
}
