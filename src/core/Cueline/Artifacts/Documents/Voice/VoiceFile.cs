namespace Cueline.Artifacts;

/// <summary>
/// Reads the narration the renderer already made, so the recording can wait for it.
/// <para>
/// This is the moment audio-first becomes real. Without it a step lasts exactly as long as its
/// action, and the sentences are stretched or cut to fit afterwards; with it the picture holds
/// until the narrator is finished, which is the difference between an instructional film and
/// a sped-up test.
/// </para>
/// </summary>
internal static class VoiceFile
{
    /// <summary>Name this file always has, inside a story's folder.</summary>
    public const string FileName = "voice.json";

    /// <summary>
    /// How long each step's narration lasts, or <c>null</c> when nothing has been spoken yet.
    /// <para>
    /// Nothing spoken yet is an ordinary state, not an error: it is what the very first run of
    /// a new story looks like. The film that comes out of it is timed to its actions and is worth
    /// recording again once there is speech to sit on.
    /// </para>
    /// <para>
    /// With no language named, the numbers are the longest of them all: one recording serves every
    /// language, so a picture cut to fit the English would leave the German still talking over the
    /// next screen. Naming a language asks for that language's own, which is what a story whose
    /// interface is translated needs — it is filmed once per language and each film should be no
    /// longer than it has to be.
    /// </para>
    /// </summary>
    public static IReadOnlyDictionary<int, int>? TryReadDurations(string directory, string? language = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var path = Path.Combine(directory, FileName);

        if (!File.Exists(path))
            return null;

        var document = Json.Read<VoiceDocument>(path);

        // A recording made for one language in particular waits for that language's own sentences.
        // Waiting for the longest of all of them would pad every other film with silence.
        if (language is not null && document.Languages.TryGetValue(language, out var spoken))
            return spoken.Steps.ToDictionary(s => s.N, s => s.Ms);

        var durations = new Dictionary<int, int>();

        foreach (var (step, ms) in document.LongestPerStep)
        {
            if (int.TryParse(step, out var number))
                durations[number] = ms;
        }

        return durations.Count > 0 ? durations : null;
    }

    /// <summary>
    /// When each marked word of each step is said (<c>[[at:name|words]]</c>), in milliseconds from the
    /// start of the step, by step number and then by name — or <c>null</c> when nothing is marked or
    /// nothing has been spoken yet.
    /// <para>
    /// With a language named, that language's. Without one — a recording that serves every language —
    /// the first language that marks anything in a step: a picture recorded once can light an element
    /// on one language's word only, and the first is the one the project ships first.
    /// </para>
    /// </summary>
    public static IReadOnlyDictionary<int, IReadOnlyDictionary<string, int>>? TryReadMarks(string directory, string? language = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var path = Path.Combine(directory, FileName);

        if (!File.Exists(path))
            return null;

        var document = Json.Read<VoiceDocument>(path);

        IEnumerable<VoiceLanguage> languages;

        if (language is null)
            languages = document.Languages.Values;
        else if (document.Languages.TryGetValue(language, out var own))
            languages = [own];
        else
            return null;

        var marks = new Dictionary<int, IReadOnlyDictionary<string, int>>();

        foreach (var spoken in languages)
        {
            foreach (var step in spoken.Steps)
            {
                if (step.Marks is { Count: > 0 } found)
                    marks.TryAdd(step.N, found);
            }
        }

        return marks.Count > 0 ? marks : null;
    }
}
