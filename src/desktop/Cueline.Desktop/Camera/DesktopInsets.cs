using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// Insets photographed from a desktop application during the run: the control a narration is talking
/// about, boxed, on the living window — the counterpart of the browser packages'
/// <c>InsetSource.Element(…)</c>, with a UI Automation element in place of a locator.
/// <code>
/// .Inset(InsetSource.Element(() => Window.Totals), InsetPosition.Right)
/// .Inset(InsetSource.Element(() => Window.Toolbar, highlight: () => Window.SaveButton))
/// </code>
/// <para>
/// The element is handed over as a function, like everything that touches the application in a story:
/// the story is read once without it — by <c>cueline describe</c> and <c>cueline render</c>, before
/// anything is opened — so the function is called only when the picture is taken.
/// </para>
/// <para>
/// The same picture as in a browser: the control with some of the window round it, the window slid
/// rather than cut where it meets the edge of the recorded picture, and the box drawn when the film is
/// cut, never on the application. Photographed from the screen with the covers on, so a covered control
/// is covered in the inset as it is in the film. A control outside the recorded picture cannot be
/// photographed; nothing is scrolled to bring it in.
/// </para>
/// </summary>
public static class DesktopInsets
{
    extension(InsetSource)
    {
        /// <summary>A part of the window around one control, with the control boxed.</summary>
        /// <param name="element">What finds the control, asked when the picture is taken.</param>
        /// <param name="highlight">Whether to draw a box around it.</param>
        /// <param name="padding">How much of the window around it to keep, in pixels.</param>
        public static InsetSource Element(Func<AutomationElement> element, bool highlight = true, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene =>
            {
                var stage = StageOf(scene);
                var target = Found(element());

                return Task.FromResult(Shoot(stage, target, highlight ? target : null, padding));
            });
        }

        /// <summary>
        /// A part of the window — a whole panel, a keypad — with one control inside it boxed. The
        /// picture is the region and a little room; the box is on the control.
        /// </summary>
        /// <param name="region">What finds what the picture shows, asked when it is taken.</param>
        /// <param name="highlight">What finds the control inside it to box.</param>
        /// <param name="padding">How much of the window around the region to keep, in pixels.</param>
        public static InsetSource Element(Func<AutomationElement> region, Func<AutomationElement> highlight, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(region);
            ArgumentNullException.ThrowIfNull(highlight);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene =>
            {
                var stage = StageOf(scene);

                return Task.FromResult(Shoot(stage, Found(region()), Found(highlight()), padding));
            });
        }
    }

    private static InsetPicture Shoot(IDesktopStage stage, AutomationElement region, AutomationElement? highlight, int padding)
    {
        // A recording the frame guard stopped is told here, not photographed into an inset.
        (stage as IDesktopLight)?.ThrowIfInterrupted();

        var (pictureWidth, pictureHeight) = PictureSize(stage);
        var box = Visible(BoxOf(stage, region), pictureWidth, pictureHeight)
            ?? throw new CuelineException(
                $"'{NameOf(region)}' is not in the recorded picture, so an inset cannot be photographed from it. " +
                "A control that is scrolled away or collapsed has to be brought into view by an earlier step.");
        var marked = highlight is null ? (Box?)null : BoxOf(stage, highlight);
        var window = Window(box, padding, pictureWidth, pictureHeight);

        var (left, top) = stage.Origin;
        var png = ScreenPicture.Png(left + window.X, top + window.Y, window.Width, window.Height);

        return InsetPicture.FromPng(png, marked is { } mark ? Marked(mark, window) : null);
    }

    /// <summary>
    /// The rectangle of the picture an inset shows — the region and its room, slid rather than cut at
    /// the picture's edges (<see cref="InsetWindow.Along"/>) — in the picture's own pixels. Internal so
    /// the arithmetic can be checked without a window.
    /// </summary>
    internal static Mark Window(Box region, int padding, int pictureWidth, int pictureHeight)
    {
        var (x, width) = InsetWindow.Along(region.X, region.Width, padding, pictureWidth);
        var (y, height) = InsetWindow.Along(region.Y, region.Height, padding, pictureHeight);

        var left = (int)Math.Round(x);
        var top = (int)Math.Round(y);

        return new Mark(
            left,
            top,
            Math.Max(1, Math.Min((int)Math.Round(width), pictureWidth - left)),
            Math.Max(1, Math.Min((int)Math.Round(height), pictureHeight - top)));
    }

    /// <summary>
    /// The box to draw, in the inset's own pixels, kept inside it — or <c>null</c> when the control
    /// to box is not in the inset at all. Internal so the arithmetic can be checked without a window.
    /// </summary>
    internal static PixelRect? Marked(Box mark, Mark window)
    {
        var left = Math.Max(mark.X, window.X);
        var top = Math.Max(mark.Y, window.Y);
        var right = Math.Min(mark.X + mark.Width, window.X + window.Width);
        var bottom = Math.Min(mark.Y + mark.Height, window.Y + window.Height);

        if (right <= left || bottom <= top)
            return null;

        return new PixelRect(
            (int)Math.Round(left - window.X),
            (int)Math.Round(top - window.Y),
            (int)Math.Round(right - left),
            (int)Math.Round(bottom - top));
    }

    /// <summary>
    /// The part of a box inside the recorded picture, or <c>null</c> when none of it is. Internal so the
    /// arithmetic can be checked without a window.
    /// </summary>
    internal static Box? Visible(Box box, int pictureWidth, int pictureHeight)
    {
        var left = Math.Clamp(box.X, 0, pictureWidth);
        var top = Math.Clamp(box.Y, 0, pictureHeight);
        var right = Math.Clamp(box.X + box.Width, 0, pictureWidth);
        var bottom = Math.Clamp(box.Y + box.Height, 0, pictureHeight);

        return right <= left || bottom <= top ? null : new Box(left, top, right - left, bottom - top);
    }

    /// <summary>A control's box in the picture's pixels: on the screen, less where the picture starts.</summary>
    private static Box BoxOf(IDesktopStage stage, AutomationElement element)
    {
        System.Windows.Rect bounds;

        try
        {
            bounds = element.Current.BoundingRectangle;
        }
        catch (ElementNotAvailableException)
        {
            throw new CuelineException("The control an inset was asked to photograph is gone from the application.");
        }

        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0)
            throw new CuelineException(
                $"'{NameOf(element)}' has no box on screen, so an inset cannot be photographed from it. " +
                "A control that is scrolled away or collapsed has to be brought into view by an earlier step.");

        var (left, top) = stage.Origin;

        return new Box(bounds.X - left, bounds.Y - top, bounds.Width, bounds.Height);
    }

    /// <summary>
    /// How large the recorded picture is: the stage says, or — for a stage of somebody else's making —
    /// as far as the application's window reaches from where the picture starts.
    /// </summary>
    private static (int Width, int Height) PictureSize(IDesktopStage stage)
    {
        if (stage is IDesktopPicture picture)
            return picture.Size;

        var window = stage.Window.Current.BoundingRectangle;
        var (left, top) = stage.Origin;

        return ((int)(window.X + window.Width) - left, (int)(window.Y + window.Height) - top);
    }

    private static AutomationElement Found(AutomationElement? element) => element ?? throw new CuelineException(
        "The function handed to InsetSource.Element found no control: it returned null.");

    private static string NameOf(AutomationElement element)
    {
        try
        {
            return element.Current.Name;
        }
        catch (ElementNotAvailableException)
        {
            return "the control";
        }
    }

    /// <summary>
    /// The desktop stage behind the scene — the only kind that knows where the recorded picture is on
    /// the screen.
    /// </summary>
    private static IDesktopStage StageOf(IScene scene) => scene.As<IDesktopStage>(
        "A desktop inset can only be photographed on a desktop stage.",
        "Photograph it from a desktop story.");

    /// <summary>A box in the recorded picture's own pixels.</summary>
    internal readonly record struct Box(double X, double Y, double Width, double Height);
}
