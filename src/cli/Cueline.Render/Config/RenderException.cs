namespace Cueline.Render;

/// <summary>
/// The project is wrong, or a tool it needs is not there — as opposed to a browser or a page
/// misbehaving, which the renderer never sees. Messages here are written to say what to do about it,
/// because they land in front of someone whose film did not come out.
/// </summary>
public class RenderException : Exception
{
    /// <inheritdoc cref="RenderException"/>
    public RenderException(string message)
        : base(message)
    {
    }

    /// <inheritdoc cref="RenderException"/>
    public RenderException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
