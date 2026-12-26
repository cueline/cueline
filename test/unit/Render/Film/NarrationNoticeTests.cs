using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>A narrated film says that its narrator is synthesized; a silent one says nothing.</summary>
public sealed class NarrationNoticeTests
{
    private static readonly VoiceNarrator[] Cast =
        [new("piper", "C:\\voices\\pl.onnx"), new("azure", "pl-PL-AgnieszkaNeural"), new("piper", "C:\\voices\\pl.onnx")];

    /// <summary>
    /// Why: a narrated film would not say that its narrator is synthesized, or a joined film would lose who spoke.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_films_tags_name_every_narrator_once()
    {
        var tags = new Cutter(new CutOptions { Narrators = Cast }).Tags("cueline:trailMs=500");
        var comment = tags.Single(t => t.StartsWith("comment=", StringComparison.Ordinal));

        Assert.Contains($"keywords={NarrationNotice.Keyword}", tags);
        Assert.StartsWith("comment=cueline:trailMs=500; ", comment, StringComparison.Ordinal);
        Assert.DoesNotContain("voices", comment, StringComparison.Ordinal);
        Assert.DoesNotContain("digital_source_type", comment, StringComparison.Ordinal);
        Assert.Equal([new VoiceNarrator("piper", "pl"), new VoiceNarrator("azure", "pl-PL-AgnieszkaNeural")], NarrationNotice.Read(comment));
    }

    /// <summary>
    /// Why: a film with no speech would claim an AI narration.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_silent_film_gets_no_notice()
    {
        var cutter = new Cutter(new CutOptions());

        Assert.Empty(cutter.Tags());
        Assert.DoesNotContain(cutter.Tags("cueline:trailMs=500"), t => t.Contains("AI", StringComparison.Ordinal));
        Assert.Empty(NarrationNotice.Read("cueline:trailMs=500"));
    }

    /// <summary>
    /// Why: the people watching would not be told the narration is AI-generated.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("pl", "Lektor w tym filmie jest wygenerowany przez AI (piper, głos en_US-ljspeech-high).")]
    [InlineData("en-GB", "The narration in this film is AI-generated (piper, voice en_US-ljspeech-high).")]
    public void The_description_ends_with_the_sentence_in_the_films_language(string language, string sentence)
    {
        var steps = new StepsDocument(
            Json.FormatVersion, "a-story", 0, 0, false, [language], new Dictionary<string, string> { [language] = "A story" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { [language] = new(null, ["One."]) })]);

        Assert.Equal($"One. {sentence}", FilmDescription.Text(steps, language, [new("piper", "en_US-ljspeech-high")]));
        Assert.Equal("One.", FilmDescription.Text(steps, language));
    }
}
