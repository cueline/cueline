namespace Cueline.Render.Spoken;

/// <summary>One text said in place of another: <c>Zorbicu</c> said as <c>Zorbiku</c>.</summary>
internal sealed record AliasNode(string Written, string Say) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => Say;

    /// <inheritdoc />
    public override string Plain => Say;
}
