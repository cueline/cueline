using System.Text;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Conformance;

/// <summary>
/// One frozen case: a folder under <c>cases/</c> holding what a render wrote, and what the renderer
/// made of it.
/// <code>
/// cases/01-basic/
///   steps.json  voice.json  render.json   ← input, as one render wrote it
///   timeline.json                          ← (or one per language, for a story filmed per language)
///   expected/en/plan.json  subtitles.vtt  guide.md
///   expected/pl/…
/// </code>
/// </summary>
internal static class Case
{
    /// <summary>The name an environment variable has to carry for the patterns to be rewritten rather than compared.</summary>
    public const string AcceptVariable = "CUELINE_ACCEPT";

    /// <summary>The folder holding what the renderer is expected to make.</summary>
    public const string ExpectedFolder = "expected";

    /// <summary>Whether this run rewrites the patterns instead of checking them.</summary>
    public static bool Accepting => Environment.GetEnvironmentVariable(AcceptVariable) == "1";

    /// <summary>
    /// Where a story's case lives: its place in the order, then its slug. The number is what keeps
    /// the folder listing in the order the cases are meant to be read in.
    /// </summary>
    public static string FolderFor(Story story) => $"{story.Order:00}-{story.Slug}";

    /// <summary>Every story in the Atlas example, read without a browser.</summary>
    public static IReadOnlyList<Story> Stories()
        => [.. typeof(Atlas.Example.Stories.ReadingAnEntry).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && StoryReader.Describes(type))
            .Select(StoryReader.Read)
            .OrderBy(story => story.Order)];

    /// <summary>Every frozen case, by folder name.</summary>
    public static IReadOnlyList<string> Frozen()
        => Directory.Exists(Sandbox.Cases)
            ? [.. Directory.GetDirectories(Sandbox.Cases).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)]
            : [];

    /// <summary>
    /// What the renderer makes of one frozen case, file by file, keyed by where the pattern for it is
    /// kept. The film itself is not among them — it needs the recording, which a case does not keep —
    /// but everything that decides what the film is, is.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Cut(string folder)
    {
        var steps = Json.Read<StepsDocument>(Path.Combine(folder, StepsFile.FileName));
        var voicePath = Path.Combine(folder, VoiceFile.FileName);
        var voice = File.Exists(voicePath) ? Json.Read<VoiceDocument>(voicePath) : null;
        var inputs = Json.Read<RenderInputs>(Path.Combine(folder, RenderInputs.FileName));

        var made = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var language in steps.Languages)
        {
            var run = steps.PerLanguage ? Path.Combine(folder, language) : folder;
            var timeline = Json.Read<TimelineDocument>(Path.Combine(run, TimelineFile.FileName));

            var plan = FilmPlan.Build(
                timeline,
                steps,
                voice,
                language,
                inputs.ParagraphPauseMs,
                inputs.Slates.GetValueOrDefault(language),
                leadInMs: inputs.LeadInMs.GetValueOrDefault(language),
                pictureWidth: inputs.Width,
                pictureHeight: inputs.Height);

            var expected = Path.Combine(ExpectedFolder, language);

            made[Path.Combine(expected, "plan.json")] = Json.ToText(plan);
            made[Path.Combine(expected, "subtitles.vtt")] = Subtitles.ToText(plan);
            made[Path.Combine(expected, Guide.FileName)] = Guide.Page(plan, steps, language);
        }

        return made;
    }

    /// <summary>Writes a file the way every file in a case is written: UTF-8 with no mark, and "\n" only.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        File.WriteAllText(path, text.ReplaceLineEndings("\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
