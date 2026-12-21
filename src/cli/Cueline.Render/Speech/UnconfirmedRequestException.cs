namespace Cueline.Render.Speech;

/// <summary>
/// A request that must not be done twice was sent, and no answer came back: the service may or may
/// not have done it. The caller looks before it asks again.
/// </summary>
internal sealed class UnconfirmedRequestException : RenderException
{
    /// <inheritdoc cref="UnconfirmedRequestException"/>
    public UnconfirmedRequestException(string message)
        : base(message)
    {
    }
}
