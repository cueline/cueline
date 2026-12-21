namespace Cueline.Artifacts;

/// <summary>
/// One word of a paragraph and when it is said, in milliseconds from the start of its clip. The word
/// is as the narrator said it (<c>Zorbiku</c>), not as the screen shows it.
/// </summary>
internal sealed record VoiceWord(string Word, int StartMs, int EndMs);
