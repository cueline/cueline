using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Subtitles that follow the narrator word by word: <c>"subtitles": { "wordByWord": true }</c>.
/// </summary>
public sealed class WordByWordSubtitlesTests
{
    /// <summary>
    /// Why: word by word, the WebVTT file stays valid WebVTT — a STYLE block before the first cue, and a
    /// timestamp before every word but the first, each inside its cue and after the one before — and
    /// a character WebVTT reads as markup is escaped, now that a line holds tags.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_webvtt_file_says_when_each_word_is_said()
    {
        var text = Subtitles.ToText(Plan(new PlacedClip(1, "a.wav", 1000, 2000, "Click Save & go.")
        {
            Words = [new("Click", 0, 300), new("Save", 300, 800), new("&", 800, 900), new("go.", 1000, 1600)],
        }));

        Assert.Equal(
            $"""
            WEBVTT

            STYLE
            {Subtitles.FutureStyle}

            00:00:01.000 --> 00:00:03.000
            Click <00:00:01.300>Save <00:00:01.800>&amp; <00:00:02.000>go.

            """.ReplaceLineEndings("\n"),
            text);
    }

    /// <summary>
    /// Why: two words a service timed at the same moment, or a word timed past its cue, must not make a
    /// timestamp WebVTT forbids — equal to the one before, or outside the cue.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void No_timestamp_falls_outside_its_cue_or_repeats_the_one_before()
    {
        var text = Subtitles.ToText(Plan(new PlacedClip(1, "a.wav", 0, 1000, "a b c")
        {
            Words = [new("a", 0, 0), new("b", 0, 0), new("c", 1000, 1000)],
        }));

        Assert.Contains("a <00:00:00.001>b c", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: without the setting nothing changes — the plan carries no words, and the WebVTT and SubRip
    /// files are byte for byte what they were, which the conformance suite holds every renderer to.
    /// With it, the SubRip file, which cannot say it, is still the same.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Off_by_default_and_never_in_the_subrip_file()
    {
        var timeline = new TimelineDocument(Json.FormatVersion,
        [
            new TimelineTakeEntry(0, "take-0.webm", 0, [new TimelineStepEntry(1, 0, 3000, 3000)], [], null),
        ]);

        var steps = new StepsDocument(Json.FormatVersion, "s", 0, 0, false, ["en"], new Dictionary<string, string>(),
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["Open Zorbic now."]) })]);

        var voice = new VoiceDocument(Json.FormatVersion, "s", new Dictionary<string, VoiceLanguage>
        {
            ["en"] = new("v", [new VoiceStepEntry(1, 2000, [new VoiceClip("voice/en/1-0.wav", 2000, [new("Open", 100, 500), new("Zorpik", 600, 1200), new("now.", 1300, 1900)])])]),
        }, new Dictionary<string, int> { ["1"] = 2000 });

        var plain = FilmPlan.Build(timeline, steps, voice, "en", 400);
        var words = FilmPlan.Build(timeline, steps, voice, "en", 400, wordByWord: true);

        Assert.Null(plain.Clips[0].Words);
        Assert.Equal([new VoiceWord("Open", 100, 500), new VoiceWord("Zorbic", 600, 1200), new VoiceWord("now.", 1300, 1900)], words.Clips[0].Words);
        Assert.Equal("WEBVTT\n\n00:00:00.000 --> 00:00:02.000\nOpen Zorbic now.\n", Subtitles.ToText(plain));
        Assert.Equal(Json.ToText(plain), Json.ToText(words with { Clips = [words.Clips[0] with { Words = null }] }));
        Assert.Equal(Subtitles.ToSrt(plain), Subtitles.ToSrt(words));
    }

    /// <summary>
    /// Why: burned into a vertical or square version, a subtitle fills in word by word: grey (the
    /// style's secondary colour) until said, with a \kf before each word for as long as it lasts — and
    /// broken into two lines exactly where it would be without the tags.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_burned_subtitles_fill_in_word_by_word()
    {
        var plan = Plan(new PlacedClip(1, "a.wav", 1000, 3000, "Open the settings and choose a voice")
        {
            Words =
            [
                new("Open", 100, 400), new("the", 400, 550), new("settings", 550, 1100), new("and", 1200, 1350),
                new("choose", 1350, 1800), new("a", 1800, 1850), new("voice", 1850, 2600),
            ],
        });

        var script = BurnedSubtitles.Script(plan, SocialFormat.Vertical);
        var line = script.Split('\n').Single(l => l.StartsWith("Dialogue:", StringComparison.Ordinal));

        Assert.Contains("&H00FFFFFF,&H009E9E9E,", script, StringComparison.Ordinal);
        Assert.EndsWith(
            @",,{\k10}{\kf30}Open {\kf15}the {\kf55}settings\N{\k10}{\kf15}and {\kf45}choose {\kf5}a {\kf75}voice",
            line,
            StringComparison.Ordinal);
        Assert.Contains("&H00FFFFFF,&H00FFFFFF,", BurnedSubtitles.Script(Plan(new PlacedClip(1, "a.wav", 0, 1000, "Plain.")), SocialFormat.Vertical), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a paragraph cut into pieces gives each piece a share of its time by its letters, and a
    /// narrator who hurries through the first half and slows in the second would otherwise have words
    /// fill outside the piece they are in. Word by word, each piece is up from its first word to its
    /// last, and never over the next.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Each_burned_piece_is_up_while_its_own_words_are_said()
    {
        var text = "Open the settings page first and then choose the voice that reads every film aloud";
        var said = text.Split(' ');

        // The first eight words in half a second, the rest slowly.
        var words = said.Select((w, i) => i < 8 ? new VoiceWord(w, i * 60, (i * 60) + 50) : new VoiceWord(w, 1000 + ((i - 8) * 900), 1000 + ((i - 8) * 900) + 800)).ToList();
        var script = BurnedSubtitles.Script(Plan(new PlacedClip(1, "a.wav", 0, 8000, text) { Words = words }), SocialFormat.Vertical);
        var shown = script.Split('\n').Where(l => l.StartsWith("Dialogue:", StringComparison.Ordinal)).Select(l => l.Split(',')).ToList();

        Assert.True(shown.Count > 1, "the paragraph is cut into pieces");

        var pieces = Subtitles.Pieces(Plan(new PlacedClip(1, "a.wav", 0, 8000, text) { Words = words }), SocialFormat.Vertical.LineChars);

        for (var i = 0; i < pieces.Count; i++)
        {
            var from = TimeSpan.Parse(shown[i][1], System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds;
            var to = TimeSpan.Parse(shown[i][2], System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds;

            Assert.True(from <= pieces[i].Words![0].StartMs, $"piece {i} comes up at {from}, after its first word");
            Assert.True(to >= pieces[i].Words![^1].EndMs, $"piece {i} goes at {to}, before its last word");

            if (i > 0)
                Assert.True(from >= TimeSpan.Parse(shown[i - 1][2], System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds, "two pieces up at once");
        }
    }

    private static FilmPlan Plan(params PlacedClip[] clips)
        => new([new FilmSegment(0, 0, 10_000)], clips, [], 10_000);
}
