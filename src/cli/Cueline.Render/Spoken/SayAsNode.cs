namespace Cueline.Render.Spoken;

/// <summary>Text the engine reads by its meaning: <c>characters</c>, <c>date</c>, <c>cardinal</c>...</summary>
internal sealed record SayAsNode(string InterpretAs, string? Format, string Text) : SpokenNode
{
    /// <inheritdoc />
    public override string Canonical => $"[[as:{InterpretAs}{(Format is null ? string.Empty : "/" + Format)}|{Text}]]";

    /// <inheritdoc />
    public override string Plain => Text;
}
