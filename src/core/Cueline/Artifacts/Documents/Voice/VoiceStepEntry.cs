namespace Cueline.Artifacts;

/// <summary>
/// What is said over one step, in one language. <see cref="Ms"/> is the whole of it, paragraphs and
/// the pauses between them included.
/// </summary>
/// <param name="N">The step's number.</param>
/// <param name="Ms">How long all of it lasts.</param>
/// <param name="Clips">One per paragraph, in order.</param>
/// <param name="Marks">
/// When each word the cues mark with <c>[[at:name|words]]</c> is said, in milliseconds from the start
/// of the step, by name (<c>""</c> for an unnamed one); <c>null</c> when no word is marked. A filmed
/// run does the step's <c>.At(name, ...)</c> at that moment.
/// </param>
internal sealed record VoiceStepEntry(int N, int Ms, IReadOnlyList<VoiceClip> Clips, IReadOnlyDictionary<string, int>? Marks = null);
