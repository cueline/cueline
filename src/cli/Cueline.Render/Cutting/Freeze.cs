namespace Cueline.Render;

/// <summary>One picture held in the middle of motion.</summary>
/// <param name="AtMs">When the held picture first shows.</param>
/// <param name="HeldMs">How long it stays up.</param>
internal sealed record Freeze(int AtMs, int HeldMs);
