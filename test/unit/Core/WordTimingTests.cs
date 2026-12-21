using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// When each word is said — estimated, aligned onto the written words, turned into the moment of a
/// marked word — and the marked words themselves, from the cue to the step.
/// </summary>
public sealed class WordTimingTests : IDisposable
{
    private readonly TempFolder root = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => root.Dispose();

    // --- the mark in the cue ---------------------------------------------------------------------

    /// <summary>
    /// Why: [[at:save|Save]] is read and shown as the words it wraps — subtitles, the guide and the
    /// narrator see "Save" — and the clip is keyed exactly as without the mark, so marking a word in a
    /// story never pays for a sentence again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_marked_word_reads_and_sounds_as_its_words_and_keeps_the_clip()
    {
        var config = Config();
        var warnings = new List<string>();

        var plain = Speaking.Prepare(config, "Press Save to keep it.", Language.Parse("en"), config.VoiceFor(Language.Parse("en")), _ => new Silent(), warnings);
        var named = Speaking.Prepare(config, "Press [[at:save|Save]] to keep it.", Language.Parse("en"), config.VoiceFor(Language.Parse("en")), _ => new Silent(), warnings);
        var unnamed = Speaking.Prepare(config, "Press [[at:Save]] to keep it.", Language.Parse("en"), config.VoiceFor(Language.Parse("en")), _ => new Silent(), warnings);

        Assert.Equal(plain.Line.Canonical, named.Line.Canonical);
        Assert.Equal(plain.Line.Canonical, unnamed.Line.Canonical);
        Assert.Equal("Press Save to keep it.", named.Line.PlainText);
        Assert.Equal("Press Save to keep it.", Pronunciation.None.Write("Press [[at:save|Save]] to keep it."));
        Assert.Equal("Press Save to keep it.", Pronunciation.None.Write("Press [[at:Save]] to keep it."));
        Assert.Empty(warnings);
    }

    /// <summary>
    /// Why: the moment of a marked word is found by its place among the words the viewer reads — so a
    /// mark after a pause, after a brand token, or glued to the word before it has to count the words
    /// exactly as the subtitles show them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_mark_is_found_among_the_words_as_they_are_read()
    {
        Assert.Equal([("save", 1), ("cancel", 4)], Directives.Anchors("Press [[at:save|Save]] or, [[pause:300]] later, [[at:cancel|Cancel]]."));
        Assert.Equal([(string.Empty, 2)], Directives.Anchors("Kliknij przycisk [[at:Zapisz zmiany]] na dole."));
        Assert.Equal([("x", 0)], Directives.Anchors("do[[at:x|Save]] now"));
        Assert.Equal([(string.Empty, 1)], Directives.Anchors("Click [[pause:300]][[at:Save]] now"));
        Assert.Equal([("y", 1)], Directives.Anchors("Click [[at:y| Save]] now"));

        var brand = new Pronunciation(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["app"] = new Dictionary<string, string> { ["default"] = "Zorbic Cloud", ["pl"] = "Zorpik" },
        });

        Assert.Equal([("menu", 4)], Directives.Anchors(brand.WriteTokens("Open [[app]] and [[at:menu|Menu]].")));
    }

    /// <summary>
    /// Why: a marked word with nothing to do on it, something to do on a word one language forgot to
    /// mark, or a word marked twice would each make a film in which nothing lights up where the story
    /// says it does — found when the story is read, before anything is said or recorded.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_mark_and_its_action_are_held_to_each_other_when_the_story_is_read()
    {
        var unmarked = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(ActionWithoutMark)));
        var undone = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(MarkWithoutAction)));
        var twice = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(MarkedTwice)));
        var fine = StoryReader.Read(typeof(MarkedInBothLanguages));

        Assert.Contains("'pl'", unmarked.Message, StringComparison.Ordinal);
        Assert.Contains("[[at:save|...]]", unmarked.Message, StringComparison.Ordinal);
        Assert.Contains(".At(\"cancel\"", undone.Message, StringComparison.Ordinal);
        Assert.Contains("twice", twice.Message, StringComparison.Ordinal);
        Assert.Equal(["save"], fine.Steps[0].Step.WordActions.Keys);
        Assert.Throws<InvalidOperationException>(() => Step.OffCamera(() => Task.CompletedTask).At("x", () => Task.CompletedTask));
        Assert.Throws<InvalidOperationException>(() => Step.Clip("intro.mp4").At("x", () => Task.CompletedTask));
        Assert.Throws<ArgumentException>(() => Step.Still().At("not a name", () => Task.CompletedTask));
        Assert.Throws<InvalidOperationException>(() => Step.Still().At(() => Task.CompletedTask).At(() => Task.CompletedTask));
    }

    // --- the times of the words -----------------------------------------------------------------

    /// <summary>
    /// Why: an engine that cannot tell when words are said (Piper, a program) still has to place a
    /// marked word and a word-by-word subtitle: the estimate has every word in order, inside the clip,
    /// longer words taking longer and a breath after a full stop.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_estimate_spreads_the_words_over_the_clip_by_their_length()
    {
        var words = WordTimes.Estimate("Open the configuration. Then go.", 3000);

        Assert.Equal(["Open", "the", "configuration.", "Then", "go."], words.Select(w => w.Word));
        Assert.True(words[0].StartMs > 0 && words[^1].EndMs < 3000, "a voice starts and ends with a little silence");
        Assert.True(words.Zip(words.Skip(1)).All(p => p.First.EndMs <= p.Second.StartMs), "words follow one another");
        Assert.True(words[2].EndMs - words[2].StartMs > 3 * (words[1].EndMs - words[1].StartMs), "a long word takes longer");
        Assert.True(words[3].StartMs - words[2].EndMs > 0, "a full stop is a breath");
        Assert.Empty(WordTimes.Estimate("   ", 1000));
    }

    /// <summary>
    /// Why: the narrator's words and the viewer's differ — "Zorpiku" said for "Zorbicu" written, a date
    /// said in several words, a full stop timed as a word of its own. The words that read the same keep
    /// their times, and the others share the time between them, so a mark lands on the written word.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_spoken_times_are_moved_onto_the_written_words()
    {
        VoiceWord[] spoken =
        [
            new("Otwórz", 100, 400), new("Zorpiku", 450, 900), new("dwunastego", 1000, 1500),
            new("listopada", 1500, 2000), new("i", 2050, 2100), new("Zapisz", 2200, 2600),
        ];

        var same = WordTimes.Align("Otwórz Zorbicu dwunastego listopada i Zapisz", spoken, 3000);
        var moved = WordTimes.Align("Otwórz Zorbicu 12.11 i Zapisz.", spoken, 3000);

        Assert.Equal(spoken.Select(w => w.StartMs), same.Select(w => w.StartMs));
        Assert.Equal(["Otwórz", "Zorbicu", "12.11", "i", "Zapisz."], moved.Select(w => w.Word));
        Assert.Equal(100, moved[0].StartMs);
        Assert.Equal(2050, moved[3].StartMs);
        Assert.Equal(2200, moved[4].StartMs);
        Assert.InRange(moved[1].StartMs, 400, moved[2].StartMs);
        Assert.InRange(moved[2].StartMs, moved[1].EndMs, 2050);
        Assert.Equal(WordTimes.Estimate("Bez czasów.", 900), WordTimes.Align("Bez czasów.", null, 900));
    }

    /// <summary>
    /// Why: Google says only when a word starts, and a service may time its last word past the end of
    /// the file ffprobe measured. Made safe, every word ends where the next begins at the latest, and
    /// nothing lies outside the clip.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Times_from_a_service_are_put_in_order_and_inside_the_clip()
    {
        var normal = WordTimes.Normalize([new("b", 500, 500), new("a", 0, 0), new("c", 900, 1400)], 1200);

        Assert.Equal([new VoiceWord("a", 0, 500), new VoiceWord("b", 500, 900), new VoiceWord("c", 900, 1200)], normal);
    }

    // --- from the narrator to the recording ------------------------------------------------------

    /// <summary>
    /// Why: a marked word becomes a moment in voice.json, counted from the start of the step — the
    /// paragraphs before it and the breaths between them included. Said by an engine that cannot time
    /// words, the words are estimated and written as estimated; a paragraph without a mark, in a
    /// project that asked for nothing, keeps voice.json exactly as it was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_marked_word_becomes_a_moment_in_the_step_estimated_where_the_engine_cannot_tell()
    {
        var result = await new Narrator(Config(), _ => new Silent(), new Lasting(2000), new SpeechCache(Path.Combine(root, "cache")))
            .SpeakAsync(Steps(["First we look around.", "Then press [[at:save|Save]] now."], ["Nothing to mark."]), Path.Combine(root, "out"), Ct);

        var first = result.Voice.Languages["en"].Steps[0];
        var second = result.Voice.Languages["en"].Steps[1];
        var marked = first.Clips[1];
        var save = WordTimes.Estimate("Then press Save now.", 2000)[2].StartMs;

        Assert.Null(first.Clips[0].Words);
        Assert.True(marked.WordsEstimated);
        Assert.Equal(["Then", "press", "Save", "now."], marked.Words!.Select(w => w.Word));
        Assert.Equal(new Dictionary<string, int> { ["save"] = 2000 + 400 + save }, first.Marks);
        Assert.Null(second.Marks);
        Assert.Null(second.Clips[0].Words);
        Assert.Null(second.Clips[0].WordsEstimated);

        var written = File.ReadAllText(Path.Combine(root, "out", VoiceFile.FileName));

        Assert.Contains("\"marks\"", written, StringComparison.Ordinal);
        Assert.Contains("\"wordsEstimated\": true", written, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: where the engine timed the words, the moment is the engine's own — never an estimate — and
    /// the timings it gave are kept as they are, not marked as estimated.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_marked_word_said_by_an_engine_that_times_words_lands_on_its_time()
    {
        var config = Config() with { WordTimings = true };
        var result = await new Narrator(config, _ => new Timed(), new Lasting(4000), new SpeechCache(Path.Combine(root, "cache")))
            .SpeakAsync(Steps(["Then press [[at:Save]] now."]), Path.Combine(root, "out"), Ct);

        var step = result.Voice.Languages["en"].Steps[0];

        Assert.Equal(new Dictionary<string, int> { [string.Empty] = 2000 }, step.Marks);
        Assert.Null(step.Clips[0].WordsEstimated);
        Assert.Equal(new VoiceWord("Save", 2000, 3000), step.Clips[0].Words![2]);
    }

    /// <summary>
    /// Why: a recording made once for every language lights an element on one language's word — the
    /// first one's — and a recording made for one language follows that language's own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_recording_reads_the_moments_of_its_own_language_or_the_first()
    {
        var document = new VoiceDocument(Json.FormatVersion, "s", new Dictionary<string, VoiceLanguage>
        {
            ["en"] = new("a", [new VoiceStepEntry(1, 3000, [], new Dictionary<string, int> { ["save"] = 700 })]),
            ["pl"] = new("b", [new VoiceStepEntry(1, 3500, [], new Dictionary<string, int> { ["save"] = 1900 })]),
        }, new Dictionary<string, int> { ["1"] = 3500 });

        Json.Write(document, root, VoiceFile.FileName);

        Assert.Equal(700, VoiceFile.TryReadMarks(root)![1]["save"]);
        Assert.Equal(1900, VoiceFile.TryReadMarks(root, "pl")![1]["save"]);
        Assert.Null(VoiceFile.TryReadMarks(Path.Combine(root, "nothing-here")));
    }

    /// <summary>
    /// Why: on a filmed run each word's action happens at its moment, counted from the start of the
    /// step and beside the step's own action, in the order the words are said — not in the order the
    /// story registered them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_filmed_step_does_each_word_at_its_moment()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var done = new List<(string Name, long Ms)>();

        Task Note(string name)
        {
            done.Add((name, clock.ElapsedMilliseconds));

            return Task.CompletedTask;
        }

        await new PagelessStage().PlayAsync(
            [
                Step.Still()
                    .Cue("en", "[[at:late|Late]] and [[at:early|early]].")
                    .At("late", () => Note("late"))
                    .At("early", () => Note("early")),
            ],
            new PlayOptions
            {
                Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(700) },
                WordMarks = new Dictionary<int, IReadOnlyDictionary<string, TimeSpan>>
                {
                    [1] = new Dictionary<string, TimeSpan> { ["late"] = TimeSpan.FromMilliseconds(500), ["early"] = TimeSpan.FromMilliseconds(150) },
                },
            });

        Assert.Equal(["early", "late"], done.Select(d => d.Name));
        Assert.InRange(done[0].Ms, 150 - 30, 500);
        Assert.InRange(done[1].Ms, 500 - 30, 700 + 200);
    }

    /// <summary>
    /// Why: with no narrator to keep time with, a step's words are done before its action, in the
    /// order the cue says them — not the order the story happened to register them — and a word whose
    /// action fails fails the step, as it would in the film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_run_without_narration_does_the_words_first_in_the_order_they_are_said()
    {
        var done = new List<string>();

        await new PagelessStage().PlayAsync(
        [
            Step.Do(() => { done.Add("action"); return Task.CompletedTask; })
                .Cue("en", "[[at:first|First]], then [[at:second|second]].")
                .At("second", () => { done.Add("second"); return Task.CompletedTask; })
                .At("first", () => { done.Add("first"); return Task.CompletedTask; }),
        ]);

        Assert.Equal(["first", "second", "action"], done);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new PagelessStage().PlayAsync(
        [
            Step.Still().Cue("en", "[[at:Gone]].").At(() => throw new InvalidOperationException("not there")),
        ]));
    }

    // --- material --------------------------------------------------------------------------------

    private static RenderConfig Config() => new()
    {
        Languages = [Language.Parse("en")],
        Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = new("piper", "en_US-test") },
        ParagraphPauseMs = 400,
    };

    private static StepsDocument Steps(params string[][] steps) => new(
        Json.FormatVersion,
        "words",
        0,
        0,
        false,
        ["en"],
        new Dictionary<string, string> { ["en"] = "Words" },
        [.. steps.Select((cues, i) => new StepEntry(i + 1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, cues) }))]);

    /// <summary>An engine that writes a file and says nothing about its words, as Piper does.</summary>
    private class Silent : ISpeechEngine
    {
        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }

    /// <summary>An engine that times its words: one second a word.</summary>
    private sealed class Timed : Silent, ISpeechEngine
    {
        public async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
        {
            await SpeakAsync(request.Line.PlainText, request.Voice.Voice, request.Language, request.OutputPath, cancellationToken);

            return new SpeechResult(request.WordTimings
                ? [.. WordTimes.Split(request.Line.PlainText).Select((w, i) => new VoiceWord(w, i * 1000, (i + 1) * 1000))]
                : null);
        }
    }

    private sealed class Lasting(int ms) : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken cancellationToken) => Task.FromResult(ms);
    }

    private sealed class ActionWithoutMark
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still()
                .Cue("en", "Press [[at:save|Save]].")
                .Cue("pl", "Naciśnij Zapisz.")
                .At("save", () => Task.CompletedTask),
        ];
    }

    private sealed class MarkWithoutAction
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still()
                .Cue("en", "Press [[at:cancel|Cancel]]."),
        ];
    }

    private sealed class MarkedTwice
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still()
                .Cue("en", "[[at:save|Save]], then [[at:save|Save]] again.")
                .At("save", () => Task.CompletedTask),
        ];
    }

    private sealed class MarkedInBothLanguages
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still()
                .Cue("en", "Press [[at:save|Save]].")
                .Cue("pl", "Naciśnij [[at:save|Zapisz]].")
                .At("save", () => Task.CompletedTask),
        ];
    }
}
