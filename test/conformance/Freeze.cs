using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

using Xunit;

namespace Cueline.Conformance;

/// <summary>
/// Turns the last render of each story into its case. Never part of an ordinary run.
/// <para>
/// This is the only step that needs the real thing — a browser, a voice and ffmpeg. Everything it
/// produces is plain files, so the check that follows runs anywhere in a second, and so would the
/// same check written in TypeScript or Python against the same folder.
/// </para>
/// <code>
/// dotnet build conformance
/// cueline render test/fixtures/atlas/bin/Debug/net10.0/Atlas.Example.dll reading-two-entries
/// dotnet test conformance --filter "FullyQualifiedName~Freeze" -- xUnit.Explicit=only
/// </code>
/// </summary>
public sealed class Freeze(ITestOutputHelper output)
{
    // Explicit: it rewrites cases from the last render, so it runs by hand only — see test/conformance/README.md.
    [Fact(Explicit = true)]
    public async Task Every_rendered_story_into_its_case()
    {
        var config = ProjectConfig.Load(Sandbox.Example);
        var frozen = new List<string>();

        foreach (var story in Case.Stories())
        {
            var made = ProjectRoot.ArtifactsFor(story.Slug, Sandbox.Example);

            // Not rendered, or rendered before speech was made: nothing worth keeping yet.
            if (!File.Exists(Path.Combine(made, VoiceFile.FileName)))
                continue;

            var into = Path.Combine(Sandbox.Cases, Case.FolderFor(story));

            // Whole, so a case never keeps a file from a run it no longer describes.
            if (Directory.Exists(into))
                Directory.Delete(into, recursive: true);

            Copy(made, into, StepsFile.FileName);
            Copy(made, into, VoiceFile.FileName);

            var steps = Json.Read<StepsDocument>(Path.Combine(into, StepsFile.FileName));
            var leadIn = new Dictionary<string, int>(StringComparer.Ordinal);
            var slates = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);

            foreach (var language in steps.Languages)
            {
                var run = steps.PerLanguage ? Path.Combine(made, language) : made;

                Copy(run, steps.PerLanguage ? Path.Combine(into, language) : into, TimelineFile.FileName);

                slates[language] = await ClapsAsync(run, Json.Read<TimelineDocument>(Path.Combine(run, TimelineFile.FileName)));

                // The same rule as the render: a language with no title gets no card.
                leadIn[language] =
                    config.Look.Bumper is { Seconds: > 0 } bumper &&
                    !string.IsNullOrWhiteSpace(steps.Titles.GetValueOrDefault(language))
                        ? (int)Math.Round(bumper.Seconds * 1000)
                        : 0;
            }

            Case.Write(
                Path.Combine(into, RenderInputs.FileName),
                Json.ToText(new RenderInputs(
                    config.ParagraphPauseMs,
                    config.Capture.Width,
                    config.Capture.Height,
                    leadIn,
                    slates)));

            foreach (var (path, text) in Case.Cut(into))
                Case.Write(Path.Combine(into, path), text);

            frozen.Add(Case.FolderFor(story));
        }

        Assert.True(frozen.Count > 0, "Nothing to freeze. Render a story first — see test/conformance/README.md.");

        output.WriteLine($"frozen: {string.Join(", ", frozen)}");
    }

    /// <summary>
    /// Where the clapperboard is in each take's video. Measured the same way <c>cueline cut</c>
    /// measures it — this is the one number a case cannot be cut without and cannot work out later.
    /// </summary>
    private static async Task<Dictionary<int, int>> ClapsAsync(string run, TimelineDocument timeline)
    {
        var finder = new SlateFinder();
        var found = new Dictionary<int, int>();

        foreach (var take in timeline.Takes.Where(t => t.Video is not null && t.SlateEndedAtMs is not null))
        {
            found[take.N] = await finder.FindAsync(Path.Combine(run, "record", take.Video!), SlateCard.Rgb, CancellationToken.None)
                ?? throw new InvalidOperationException($"No clapperboard in take {take.N} of '{run}'.");
        }

        return found;
    }

    private static void Copy(string from, string into, string file)
        => Case.Write(Path.Combine(into, file), File.ReadAllText(Path.Combine(from, file)));
}
