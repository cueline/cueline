namespace Cueline.Render.Spoken;

/// <summary>Words said with stress, from <c>[[em:zapisz]]</c>.</summary>
internal sealed record EmphasisPart(IReadOnlyList<UtterancePart> Inner, string Written) : UtterancePart;
