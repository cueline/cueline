namespace Cueline.Artifacts;

/// <summary>
/// The narration, once it exists: which file says which paragraph, and how long each one lasts.
/// Written before anything is recorded, because the picture is what waits.
/// <para>
/// <c>LongestPerStep</c> is the one the recorder actually reads, keyed by step number. <b>One
/// recording serves every language</b> — the picture is the same in all of them — so a step has to
/// stay on screen for the longest of its sentences, not for any one language's. A film cut to fit
/// the English would leave the German still talking over the next screen.
/// </para>
/// </summary>
internal sealed record VoiceDocument(
    string Cueline,
    string Slug,
    IReadOnlyDictionary<string, VoiceLanguage> Languages,
    IReadOnlyDictionary<string, int> LongestPerStep);
