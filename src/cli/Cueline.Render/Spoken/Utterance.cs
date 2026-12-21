namespace Cueline.Render.Spoken;

/// <summary>
/// One paragraph as the narrator is meant to say it — before anything is decided about which engine
/// says it, or how.
/// <para>
/// The written text has been taken apart into what is plain prose, what the lexicon recognised, and
/// what the story asked for in brackets (a pause, a stressed word, a date). Nothing here knows about
/// SSML or about a particular service: <see cref="SpeechAdapter"/> decides that per engine, and the
/// screen never sees any of it.
/// </para>
/// </summary>
/// <param name="Parts">The paragraph, in order.</param>
/// <param name="Role">The voice from <c>"cast"</c> that reads it, from <c>[[voice:role]]</c>, or <c>null</c> for the language's own.</param>
/// <param name="Style">A speaking style for this paragraph alone, from <c>[[style:name]]</c>, or <c>null</c>.</param>
internal sealed record Utterance(IReadOnlyList<UtterancePart> Parts, string? Role = null, string? Style = null)
{
    /// <summary>Whether this is nothing but prose — no lexicon word, no bracket of any kind.</summary>
    public bool IsPlain => Parts.All(p => p is PlainPart);
}
