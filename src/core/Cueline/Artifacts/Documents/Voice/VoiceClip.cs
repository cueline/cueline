namespace Cueline.Artifacts;

/// <summary>
/// One paragraph, as a file and a duration — and, when anything needs them, when each word is said.
/// </summary>
/// <param name="File">The audio, relative to the story's folder.</param>
/// <param name="Ms">How long it lasts.</param>
/// <param name="Words">
/// When each word is said, as the narrator said it; <c>null</c> unless word timings, word-by-word
/// subtitles or a marked word asked for them.
/// </param>
/// <param name="WordsEstimated">
/// <c>true</c> when <paramref name="Words"/> were worked out from the length of the words, because the
/// engine could not tell (Piper, a program) or the clip was made before timings were asked for;
/// <c>null</c> when the engine timed them itself.
/// </param>
internal sealed record VoiceClip(string File, int Ms, IReadOnlyList<VoiceWord>? Words = null, bool? WordsEstimated = null);
