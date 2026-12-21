namespace Cueline.Render.Spoken;

/// <summary>A pause inside a paragraph, from <c>[[pause:300]]</c>.</summary>
internal sealed record PausePart(int Ms) : UtterancePart;
