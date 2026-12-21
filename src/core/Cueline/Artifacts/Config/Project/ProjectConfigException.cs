namespace Cueline.Artifacts;

/// <summary>
/// Something in <c>cueline.json</c> is wrong: unreadable, or a value that cannot mean anything.
/// <para>
/// A problem with the project rather than a fault in Cueline, and said as one — with the setting
/// named and what it may be — so the command line prints it as a sentence and not a stack trace.
/// </para>
/// </summary>
internal sealed class ProjectConfigException : InvalidOperationException
{
    /// <inheritdoc cref="ProjectConfigException"/>
    public ProjectConfigException(string message)
        : base(message)
    {
    }

    /// <inheritdoc cref="ProjectConfigException"/>
    public ProjectConfigException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
