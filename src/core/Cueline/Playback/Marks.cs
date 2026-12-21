namespace Cueline;

/// <summary>
/// Where on screen a step went — the box of everything it touched.
/// <para>
/// Written down by the page objects, which are the only things that know: a step is a lambda, and
/// from the outside there is no way to tell what it reached for. <c>PlaywrightPageObject</c> already
/// measures the box of whatever it is about to click, point at or type into, so this is that number
/// kept rather than thrown away.
/// </para>
/// <para>
/// One list per step, emptied when the step ends. The renderer uses it to frame a close-up, and
/// nothing else needs it — which is why there are no times here: a close-up lasts as long as the
/// step it belongs to.
/// </para>
/// </summary>
public sealed class Marks
{
    private readonly List<Mark> _noted = [];

    /// <summary>
    /// Notes a box, in the page's own coordinates at the moment it was measured.
    /// <para>
    /// The viewport's coordinates, which is also the film's: the recording captures the viewport, so
    /// a box measured here is a box in the finished picture with no conversion at all.
    /// </para>
    /// </summary>
    public void Note(double x, double y, double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

        _noted.Add(new Mark(
            (int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(width), (int)Math.Round(height)));
    }

    /// <summary>Hands over what has been noted and starts again for the next step.</summary>
    internal IReadOnlyList<Mark> Take()
    {
        var taken = Peek();

        _noted.Clear();

        return taken;
    }

    /// <summary>What has been noted so far in this step, kept for the step.</summary>
    internal IReadOnlyList<Mark> Peek() => _noted.Count == 0 ? [] : _noted.ToArray();
}
