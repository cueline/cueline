namespace Cueline.Render.Spoken;

/// <summary>A word said by its phonemes.</summary>
internal sealed record PhonemeNode(string Written, string Ipa, string Fallback) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => $"[[ipa:{Ipa}]]";

    /// <inheritdoc />
    public override string Plain => Fallback;
}
