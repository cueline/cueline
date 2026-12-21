namespace Cueline.Render.Spoken;

/// <summary>Words read in another language than the sentence's, from <c>[[lang:en-US|Page Object]]</c>.</summary>
internal sealed record LanguagePart(Language Language, string Text) : UtterancePart;
