using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// The camera of the vertical and square versions: a window of the finished film, of the version's
/// shape, that follows the action.
/// <para>
/// <b>Worked out, never watched for.</b> Where the action is was written down when the story ran —
/// the box of everything each step touched (<see cref="CameraTarget"/>) — so the path is arithmetic on
/// that, the same on every machine, and checkable without producing a film. Nothing looks at the
/// picture to guess where the cursor went.
/// </para>
/// <para>
/// Three things make it watchable rather than merely correct:
/// </para>
/// <list type="bullet">
/// <item><b>Look-ahead.</b> The camera sets off for a step's target <see cref="LeadMs"/> before the
/// step begins, so the element is in frame before the cursor reaches it — a camera that chases the
/// click shows the click from behind.</item>
/// <item><b>A dead zone.</b> A target already comfortably in the window does not move it. Without one,
/// every small step to a neighbouring field is a twitch.</item>
/// <item><b>A critically damped spring.</b> The window accelerates towards a new target and settles on
/// it without overshooting, in about <see cref="SettleMs"/>; a straight line between two points starts
/// and stops with a jolt, and a spring that is not damped wobbles.</item>
/// </list>
/// <para>
/// At a cut in the film the window jumps instead: the picture changes there anyway, and a camera
/// gliding across a cut looks like it was late.
/// </para>
/// </summary>
internal static class SocialCamera
{
    /// <summary>How long before a step begins the camera sets off for what it touches.</summary>
    public const int LeadMs = 500;

    /// <summary>Roughly how long the camera takes to settle on a new target.</summary>
    public const int SettleMs = 700;

    /// <summary>
    /// How much of the window, on each side, a target has to clear to count as comfortably in view.
    /// Closer to the edge than this and the camera moves to centre it.
    /// </summary>
    public const double DeadZoneShare = 0.1;

    /// <summary>
    /// The spring's stiffness, as an angular frequency: critically damped, it is within five per cent
    /// of its target after 4.74 divided by this many seconds — <see cref="SettleMs"/>.
    /// </summary>
    private const double Omega = 4.74 * 1000 / SettleMs;

    /// <summary>
    /// The largest window of the version's shape the film holds: the whole height of a landscape
    /// film for a vertical or square version, with even sides, as encoders want.
    /// </summary>
    public static (int Width, int Height) Window(int filmWidth, int filmHeight, SocialFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);

        var width = Math.Min(filmWidth, (int)Math.Round(filmHeight * format.Width / (double)format.Height));
        var height = Math.Min(filmHeight, (int)Math.Round(width * format.Height / (double)format.Width));

        return (EvenFloor(width), EvenFloor(height));
    }

    /// <summary>
    /// Where the camera is told to look, and from when: one aim for each step that touched something,
    /// <see cref="LeadMs"/> before it begins — and, for a step that touched several things too far
    /// apart to frame together, one for each, spread over the time it took to act.
    /// </summary>
    /// <param name="targets">What each step looked at, from the plan.</param>
    /// <param name="filmWidth">How wide the finished film is.</param>
    /// <param name="filmHeight">How tall.</param>
    /// <param name="window">The camera's window, from <see cref="Window"/>.</param>
    public static List<CameraAim> Aims(
        IReadOnlyList<CameraTarget> targets, int filmWidth, int filmHeight, (int Width, int Height) window)
    {
        ArgumentNullException.ThrowIfNull(targets);

        var aims = new List<CameraAim>();

        foreach (var target in targets.OrderBy(t => t.AtMs))
        {
            var boxes = target.Boxes.Select(b => ToFilm(b, target.Aspect, filmWidth, filmHeight)).ToList();

            if (boxes.Count == 0)
                continue;

            var all = Rect.Union(boxes);

            // Everything it touched fits in the window: one aim, on all of it.
            if (all.Width <= window.Width * (1 - (2 * DeadZoneShare)) && all.Height <= window.Height * (1 - (2 * DeadZoneShare)))
            {
                aims.Add(new CameraAim(Math.Max(0, target.AtMs - LeadMs), all));
                continue;
            }

            // Too far apart: each in turn — the first before the step begins, the rest spread over the
            // time it took to act, because the timeline says what was touched but not when.
            var span = Math.Max(0, target.ActionMs - target.AtMs);

            for (var i = 0; i < boxes.Count; i++)
            {
                var at = target.AtMs + (span * i / boxes.Count);

                aims.Add(new CameraAim(Math.Max(0, at - LeadMs), boxes[i]));
            }
        }

        return aims;
    }

    /// <summary>
    /// The window's top-left corner, frame by frame — listed only where it changes, the first frame
    /// always.
    /// </summary>
    /// <param name="scene">The film, the window, and where to look.</param>
    public static List<CameraPosition> Path(CameraScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var positions = new List<CameraPosition>();
        var frames = Math.Max(1, (int)Math.Ceiling(scene.DurationMs * scene.Fps / 1000.0));
        var snapList = scene.Snaps.Distinct().Order().ToList();

        // An aim set off before a cut waits for it: gliding towards the next scene's target while the
        // last scene is still showing pans across something that has nothing to do with it.
        var aims = scene.Aims
            .Select(a => a with { AtMs = snapList.FirstOrDefault(s => s > a.AtMs && s <= a.AtMs + LeadMs, a.AtMs) })
            .OrderBy(a => a.AtMs)
            .ToList();

        var (halfWidth, halfHeight) = (scene.WindowWidth / 2.0, scene.WindowHeight / 2.0);

        // Where it starts: on the first thing anybody looks at, or in the middle of the film.
        var goal = aims.Count > 0
            ? Centre(aims[0].Box, (scene.FilmWidth / 2.0, scene.FilmHeight / 2.0), scene)
            : (X: scene.FilmWidth / 2.0, Y: scene.FilmHeight / 2.0);

        var (x, y) = goal;
        var (vx, vy) = (0.0, 0.0);
        var next = 0;
        var nextSnap = 0;
        CameraPosition? last = null;

        for (var frame = 0; frame < frames; frame++)
        {
            var ms = (int)Math.Round(frame * 1000.0 / scene.Fps);
            while (next < aims.Count && aims[next].AtMs <= ms)
            {
                goal = Centre(aims[next].Box, goal, scene);
                next++;
            }

            var snap = false;

            while (nextSnap < snapList.Count && snapList[nextSnap] <= ms)
            {
                nextSnap++;
                snap = true;
            }

            if (frame == 0 || snap)
            {
                (x, y, vx, vy) = (goal.X, goal.Y, 0, 0);
            }
            else
            {
                (x, vx) = Spring(x, vx, goal.X, 1.0 / scene.Fps);
                (y, vy) = Spring(y, vy, goal.Y, 1.0 / scene.Fps);
            }

            var position = new CameraPosition(
                frame,
                Clamp(EvenFloor((int)Math.Round(x - halfWidth)), scene.FilmWidth - scene.WindowWidth),
                Clamp(EvenFloor((int)Math.Round(y - halfHeight)), scene.FilmHeight - scene.WindowHeight));

            if (last is not { } previous || previous.X != position.X || previous.Y != position.Y)
            {
                positions.Add(position);
                last = position;
            }
        }

        return positions;
    }

    /// <summary>
    /// Where the window's centre should go for a box: nowhere, when the box is already comfortably in
    /// the window as it will stand; centred on the box otherwise — and always kept inside the film.
    /// </summary>
    private static (double X, double Y) Centre(Rect box, (double X, double Y) current, CameraScene scene)
    {
        return (
            Axis(box.X, box.Width, current.X, scene.WindowWidth, scene.FilmWidth),
            Axis(box.Y, box.Height, current.Y, scene.WindowHeight, scene.FilmHeight));
    }

    private static double Axis(double start, double length, double current, int window, int film)
    {
        var half = window / 2.0;
        var margin = window * DeadZoneShare;

        // Clamped first, so "already in view" is judged against where the window really is.
        current = Math.Clamp(current, half, Math.Max(half, film - half));

        var inView = start >= current - half + margin && start + length <= current + half - margin;

        var wanted = inView ? current : start + (length / 2);

        return Math.Clamp(wanted, half, Math.Max(half, film - half));
    }

    /// <summary>
    /// One frame of a critically damped spring, solved exactly rather than stepped, so it neither
    /// overshoots nor depends on the frame rate.
    /// </summary>
    private static (double Position, double Velocity) Spring(double position, double velocity, double goal, double dt)
    {
        var offset = position - goal;
        var decay = Math.Exp(-Omega * dt);
        var term = velocity + (Omega * offset);

        return (
            goal + ((offset + (term * dt)) * decay),
            (velocity - (Omega * term * dt)) * decay);
    }

    /// <summary>A box as shares of the picture shown, in pixels of a film that fits that picture in.</summary>
    internal static Rect ToFilm(ControlBox box, double aspect, int filmWidth, int filmHeight)
    {
        // The picture shown is fitted into the film, letterboxed when the two are not the same shape —
        // as the cutter does it.
        var width = aspect > 0 ? Math.Min(filmWidth, filmHeight * aspect) : filmWidth;
        var height = aspect > 0 ? width / aspect : filmHeight;
        var (left, top) = ((filmWidth - width) / 2, (filmHeight - height) / 2);

        return new Rect(left + (box.X * width), top + (box.Y * height), box.Width * width, box.Height * height);
    }

    private static int Clamp(int value, int most) => Math.Max(0, Math.Min(value, Math.Max(0, most)));

}
