using System.Globalization;

namespace Cueline.Render.Spoken;

/// <summary>A pause.</summary>
internal sealed record PauseNode(int Ms) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => string.Create(CultureInfo.InvariantCulture, $"[[pause:{Ms}]]");

    /// <inheritdoc />
    public override string Plain => string.Empty;
}
