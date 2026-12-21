namespace Cueline;

/// <summary>
/// Where a target is in the recorded picture, in its own pixels, and the point the cursor goes to.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct TargetBox(double X, double Y, double Width, double Height)
{
    /// <summary>
    /// Where the cursor is sent: the middle of the box, unless the target worked it out itself.
    /// <para>
    /// Settable because a browser measures in single precision, and the middle of a box is worked out
    /// in single precision there. Doing the same sum in double precision moves the
    /// cursor by a fraction of a pixel — invisible, but a film that should be the same is not.
    /// </para>
    /// </summary>
    public (double X, double Y) Centre
    {
        get => _centre ?? (X + (Width / 2), Y + (Height / 2));
        init => _centre = value;
    }

    private readonly (double X, double Y)? _centre;
}
