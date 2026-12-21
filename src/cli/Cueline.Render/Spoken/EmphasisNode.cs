namespace Cueline.Render.Spoken;

/// <summary>Words said with stress.</summary>
internal sealed record EmphasisNode(IReadOnlyList<SpokenNode> Inner) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => $"[[em:{string.Concat(Inner.Select(n => n.Canonical))}]]";

    /// <inheritdoc />
    public override string Plain => string.Concat(Inner.Select(n => n.Plain));
}
