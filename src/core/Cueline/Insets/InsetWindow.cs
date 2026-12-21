namespace Cueline;

/// <summary>
/// How much of a page an inset photographed round one element shows — the same rule for every browser
/// driver, so an inset of the same element is the same picture whichever drives the page.
/// </summary>
internal static class InsetWindow
{
    /// <summary>
    /// Where the picture starts and how long it is along one side: the element and its room, moved
    /// rather than cut where it meets the edge of the page, so the element stays in the middle of
    /// the picture and keeps all of its room. Only a window longer than the page is cut, to the page.
    /// </summary>
    /// <param name="at">Where the element starts along this side, in the page's pixels.</param>
    /// <param name="length">How long the element is along this side.</param>
    /// <param name="padding">The room wanted on each side of it.</param>
    /// <param name="page">How long the visible page is along this side.</param>
    internal static (double Start, double Length) Along(double at, double length, double padding, double page)
    {
        var wanted = Math.Min(length + (2 * padding), page);
        var start = at + (length / 2) - (wanted / 2);

        start = Math.Clamp(start, 0, Math.Max(0, page - wanted));

        return (start, wanted);
    }
}
