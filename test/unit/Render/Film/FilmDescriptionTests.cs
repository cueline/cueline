using System.Text;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The plain description written beside every film: the story's own for the language, else the first
/// paragraph of the narration in the film — and the same text in the film's manifest.
/// </summary>
public sealed class FilmDescriptionTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public FilmDescriptionTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// Why: a description written for a language is what that language's film is about; the narration
    /// stands in only where the story declares none. One paragraph, so a line break in the story does not
    /// become a line break under the video.
    /// </summary>
    [Fact]
    public void The_declared_description_is_the_text_on_one_line()
    {
        var steps = Steps(descriptions: new Dictionary<string, string> { ["en"] = "How to add\n  a customer." });

        Assert.Equal("How to add a customer.", FilmDescription.Text(steps, "en"));
        Assert.Equal("Otwórz listę klientów.", FilmDescription.Text(steps, "pl"));
    }

    /// <summary>
    /// Why: without a description the film is still described, by the first thing its narrator says in
    /// that language — a step silent in it, or one only off camera, is passed over.
    /// </summary>
    [Fact]
    public void Without_a_description_the_first_paragraph_of_the_narration_stands_in()
    {
        var steps = Steps();

        Assert.Equal("Open the customer list.", FilmDescription.Text(steps, "en"));
        Assert.Equal("Otwórz listę klientów.", FilmDescription.Text(steps, "pl"));
    }

    /// <summary>
    /// Why: the steps cut from the opening (SkipUntilStep) are never heard, so what they say does not
    /// describe the film — the first paragraph of the narration is the first one in the film.
    /// </summary>
    [Fact]
    public void The_narration_cut_from_the_opening_does_not_describe_the_film()
    {
        var steps = Steps() with { SkipUntilStep = 2 };

        Assert.Equal("Click Add and type the name.", FilmDescription.Text(steps, "en"));
    }

    /// <summary>
    /// Why: a film whose story declares nothing and says nothing in a language has nothing to describe it,
    /// and an empty file would be pasted under the video as if it were a description.
    /// </summary>
    [Fact]
    public void A_film_with_nothing_to_say_gets_no_file()
    {
        var path = Path.Combine(folder, $"a-story-de{FilmDescription.Extension}");

        Assert.Null(FilmDescription.Text(Steps(), "de"));
        Assert.Null(FilmDescription.Write(Steps(), "de", path));
        Assert.False(File.Exists(path));
    }

    /// <summary>
    /// Why: the file is pasted as it is wherever the film is published, so it is plain UTF-8 without a
    /// byte order mark (which some upload forms show as a stray character), one paragraph and one line
    /// break, the same on every system.
    /// </summary>
    [Fact]
    public void The_file_is_utf8_without_a_bom_and_ends_with_one_line_feed()
    {
        var path = Path.Combine(folder, "nested", $"a-story-pl{FilmDescription.Extension}");
        var steps = Steps(descriptions: new Dictionary<string, string> { ["pl"] = "Jak dodać klienta\r\ni znaleźć go." });

        Assert.Equal(path, FilmDescription.Write(steps, "pl", path));

        var bytes = File.ReadAllBytes(path);

        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..]);
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Equal("Jak dodać klienta i znaleźć go.\n", Encoding.UTF8.GetString(bytes));
    }

    /// <summary>
    /// Why: the description is read, not heard, so a pronunciation token in it shows the brand as it is
    /// spelled, like the title and the subtitles — never the brackets.
    /// </summary>
    [Fact]
    public void A_pronunciation_token_in_the_description_is_written_out()
    {
        var pronunciation = new Pronunciation(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["app"] = new Dictionary<string, string> { ["default"] = "Zorbic", ["pl"] = "Zorpik" },
        });

        var written = pronunciation.Write(Steps(descriptions: new Dictionary<string, string> { ["pl"] = "Jak dodać klienta w [[app]]." }));

        Assert.Equal("Jak dodać klienta w Zorbic.", FilmDescription.Text(written, "pl"));
    }

    /// <summary>
    /// Why: the index and whoever publishes the film read the manifest, not the stories' code, so it
    /// carries the description beside the title and names the file beside the film, as it names the
    /// chapters.
    /// </summary>
    [Fact]
    public void The_manifest_carries_the_description_and_names_its_file()
    {
        var steps = Steps(descriptions: new Dictionary<string, string> { ["en"] = "How to add a customer." });
        File.WriteAllText(Path.Combine(folder, "a-story-en.mp4"), "film");
        FilmDescription.Write(steps, "en", Path.Combine(folder, $"a-story-en{FilmDescription.Extension}"));

        var manifest = FilmManifest.TryRead(FilmManifests.Write(Plan(), steps, "en", null, null, null, folder, "a-story-en", null, []))!;

        Assert.Equal("How to add a customer.", manifest.Description);
        Assert.Equal("a-story-en.description.txt", manifest.DescriptionFile);
    }

    /// <summary>
    /// Why: a manifest names only files that are there — a film cut before descriptions were written has
    /// none, and the index must not link to it — while the text is still known from the story.
    /// </summary>
    [Fact]
    public void A_manifest_names_no_description_file_that_is_not_there()
    {
        File.WriteAllText(Path.Combine(folder, "a-story-pl.mp4"), "film");

        var written = FilmManifests.Write(Plan(), Steps(), "pl", null, null, null, folder, "a-story-pl", null, []);
        var manifest = FilmManifest.TryRead(written)!;

        Assert.Equal("Otwórz listę klientów.", manifest.Description);
        Assert.Null(manifest.DescriptionFile);
        Assert.DoesNotContain("descriptionFile", File.ReadAllText(written), StringComparison.Ordinal);
    }

    private static FilmPlan Plan()
        => new([new FilmSegment(1, 0, 9000)], [], [new StepFrame(1, 3500), new StepFrame(2, 6100), new StepFrame(3, 8600)], 12000);

    private static StepsDocument Steps(IReadOnlyDictionary<string, string>? descriptions = null) => new(
        Json.FormatVersion,
        "a-story",
        0,
        0,
        false,
        ["en", "pl"],
        new Dictionary<string, string> { ["en"] = "Customers", ["pl"] = "Klienci" },
        [
            new StepEntry(null, "offCamera", null),
            new StepEntry(1, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new("Customers", ["Open the customer list.", "It is on the left."]),
                ["pl"] = new("Klienci", null),
            }),
            new StepEntry(2, "still", new Dictionary<string, LineEntry>
            {
                ["pl"] = new(null, ["  Otwórz listę klientów.  "]),
            }),
            new StepEntry(3, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new(null, ["Click Add and type the name."]),
                ["pl"] = new(null, ["Kliknij Dodaj i wpisz nazwisko."]),
            }),
        ],
        Descriptions: descriptions);
}
