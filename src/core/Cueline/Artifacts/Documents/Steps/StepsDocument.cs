namespace Cueline.Artifacts;

/// <summary>
/// A story as it was read out of the code, handed from the process that read it to the one that
/// will speak it.
/// <para>
/// <b>There is no hash here.</b> The cache key for speech belongs to whoever produces the speech,
/// computed over the exact text the synthesiser receives — after pronunciation tokens are expanded.
/// Hashing the raw text on the writing side would mean that fixing how a brand is pronounced left
/// every cached clip looking current, and the next film would quietly ship yesterday's
/// mispronunciation.
/// </para>
/// <para>
/// <c>Line</c> and <c>Settings</c> are what the story says about its own settings —
/// <c>[CuelineStory(Line = ...)]</c> and <c>[CuelineSetting]</c> — so the command line lays the same
/// layers over <c>cueline.json</c> as the test did (see <see cref="ConfigLayers"/>). Absent when the
/// story says nothing.
/// </para>
/// <para>
/// <c>Descriptions</c> is what the film is about in each language the story declares one for; the cut
/// takes the first paragraph of the narration for a language it leaves out. Absent when it declares none.
/// </para>
/// </summary>
internal sealed record StepsDocument(
    string Cueline,
    string Slug,
    int Order,
    int SkipUntilStep,
    bool PerLanguage,
    IReadOnlyList<string> Languages,
    IReadOnlyDictionary<string, string> Titles,
    IReadOnlyList<StepEntry> Steps,
    IReadOnlyDictionary<string, string>? Meta = null,
    string? Since = null,
    string? Line = null,
    IReadOnlyDictionary<string, string?>? Settings = null,
    IReadOnlyDictionary<string, string>? Descriptions = null);
