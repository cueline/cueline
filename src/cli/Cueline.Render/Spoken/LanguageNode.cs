namespace Cueline.Render.Spoken;

/// <summary>Words read in another language.</summary>
internal sealed record LanguageNode(Language Language, IReadOnlyList<SpokenNode> Inner) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => $"[[lang:{Language}|{string.Concat(Inner.Select(n => n.Canonical))}]]";

    /// <inheritdoc />
    public override string Plain => string.Concat(Inner.Select(n => n.Plain));
}
