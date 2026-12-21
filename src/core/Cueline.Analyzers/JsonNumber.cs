namespace Cueline.Analyzers;

/// <summary>A number in <see cref="LenientJson"/>'s tree, kept as written.</summary>
/// <param name="text">The number as the file writes it.</param>
internal sealed class JsonNumber(string text)
{
    /// <summary>The number as the file writes it.</summary>
    public string Text { get; } = text;

    /// <inheritdoc/>
    public override string ToString() => Text;
}
