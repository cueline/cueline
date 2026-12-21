using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Selenium;

namespace Cueline.Tests;

/// <summary>
/// The settings a story is recorded with: cueline.json, then the story's line, then its
/// [CuelineSetting]s — laid by the test itself, from its own folder, the same way the command line
/// lays them when it says and cuts the film.
/// </summary>
public sealed class RecordingConfigTests : IDisposable
{
    private readonly TempFolder root = new();

    [CuelineStory(Line = "admin")]
    [CuelineSetting("capture.width", "1280")]
    [CuelineSetting("look.highlight", "outline")]
    private sealed class NarrowAdminStory
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    private sealed class PlainStory
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineSetting("languages", """["pl"]""")]
    private sealed class PolishStory
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("pl", "Coś.")];
    }

    [CuelineStory(Line = "admim")]
    private sealed class MisspeltLine
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    /// <summary>
    /// Why: a story's [CuelineSetting] and its line have to reach the browser it is recorded in — the
    /// capture width from the story, the height, url and scroll from its line, the highlight from the
    /// story over the line's — and a variant never does, because it is cut from a recording that
    /// already exists. Found from a test's build folder deep inside the project, with no command line
    /// around it, as when the test is started from an IDE.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_is_recorded_with_its_line_and_its_own_settings_laid_over_the_file()
    {
        WriteProject();

        var config = ProjectRoot.ConfigFor(typeof(NarrowAdminStory), BuildFolder());

        Assert.Equal(1280, config.Capture.Width);
        Assert.Equal(900, config.Capture.Height);
        Assert.Equal("https://admin.example.com", config.Url);
        Assert.Equal("outline", config.Look.Highlight);
        Assert.Equal("center", config.Look.Scroll);
        Assert.Equal(0.7, config.Look.Watermark!.Opacity);
    }

    /// <summary>
    /// Why: the test records and the command line says and cuts, each in its own process, and the film
    /// only holds together when both read the same settings for the story — the test from the story's
    /// attributes, the command line from what the test wrote into steps.json. Resolved apart, they must
    /// come out identical, and the story's working folder must be the same one for both.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_recording_side_and_the_command_line_resolve_the_same_settings_for_a_story()
    {
        WriteProject();

        var recorded = ProjectRoot.ConfigFor(typeof(NarrowAdminStory), BuildFolder());

        var story = StoryReader.Read(typeof(NarrowAdminStory));
        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var work = workspace.ArtifactsFor(story.Slug);

        StepsFile.Write(story, work);

        var steps = Json.Read<StepsDocument>(Path.Combine(work, StepsFile.FileName));
        var cut = workspace.ConfigFor(steps);

        Assert.Equal(Json.ToText(recorded), Json.ToText(cut));
        Assert.Equal(work, ProjectRoot.ArtifactsFor(story.Slug, BuildFolder()));
    }

    /// <summary>
    /// Why: backward compatibility. A story that says nothing about its settings, in a project without
    /// lines, is recorded with cueline.json exactly as it was read before stories could change it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_that_says_nothing_is_recorded_with_the_file_as_it_stands()
    {
        Write("""
            {
              "url": "https://example.com",
              "capture": { "width": 1600, "height": 900, "zoom": 1.25 },
              "look": { "highlight": "outline" }
            }
            """);

        Assert.Equal(
            Json.ToText(ProjectConfig.Load(root)),
            Json.ToText(ProjectRoot.ConfigFor(typeof(PlainStory), BuildFolder())));
    }

    /// <summary>
    /// Why: a misspelt line must stop the recording before a browser opens, naming the line meant —
    /// not record with the file's settings and leave the mistake to be found in the film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_in_a_line_that_does_not_exist_is_not_recorded()
    {
        WriteProject();

        var error = Assert.Throws<ProjectConfigException>(() => ProjectRoot.ConfigFor(typeof(MisspeltLine), BuildFolder()));

        Assert.Contains("\"admin\"", error.Message);
    }

    /// <summary>
    /// Why: the runs themselves — Playwright's and Selenium's — read the story's own settings, not the
    /// bare file: the language a story films in by default comes from its [CuelineSetting], even where
    /// no cueline.json is found above the test at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_runs_read_the_language_from_the_story_settings()
    {
        Assert.Equal("pl", new PlaywrightRun(typeof(PolishStory)).Language);
        Assert.Equal("pl", new SeleniumRun(typeof(PolishStory)).Language);
        Assert.Equal("en", new PlaywrightRun(typeof(PlainStory)).Language);
    }

    public void Dispose() => root.Dispose();

    private void WriteProject() => Write("""
        {
          "url": "https://example.com",
          "capture": { "width": 1920, "height": 1080 },
          "look": { "highlight": "dim", "watermark": { "file": "logo.png", "opacity": 0.7 } },
          "lines": {
            "admin": {
              "url": "https://admin.example.com",
              "capture": { "width": 1600, "height": 900 },
              "look": { "highlight": "none", "scroll": "center" }
            }
          },
          "variants": {
            "short": { "look": { "watermark": { "opacity": 0.2 } } }
          }
        }
        """);

    private void Write(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);
    }

    /// <summary>Where a test's build output sits inside the project: a few folders below cueline.json.</summary>
    private string BuildFolder()
    {
        var folder = Path.Combine(root, "tests", "Shop.Films", "bin", "Debug", "net10.0");

        Directory.CreateDirectory(folder);

        return folder;
    }
}
