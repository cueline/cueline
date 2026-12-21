namespace Cueline.Render.Spoken;

/// <summary>Text, said as it is.</summary>
internal sealed record WordsNode(string Text) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => Text;

    /// <inheritdoc />
    public override string Plain => Text;
}
