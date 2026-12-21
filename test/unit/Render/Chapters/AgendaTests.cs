using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// The agenda slate ("What we will see") and the end slate, from the story to the filter graph.
/// </summary>
public sealed class AgendaTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-agenda-{Guid.NewGuid():N}");

    public AgendaTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: the agenda is computed from the story's chapters, with no hand-made page.
    /// Step.Agenda() is a clip with no file of the story's, narrated like any step, and steps.json
    /// says it is an agenda so the cut knows to draw it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_agenda_is_a_clip_cueline_draws_and_steps_json_says_so()
    {
        var step = Step.Agenda(length: TimeSpan.FromSeconds(4)).Cue("en", "Here is the plan.");

        Assert.Equal(StepKind.Clip, step.Kind);
        Assert.True(step.IsAgenda);
        Assert.Null(step.ClipFile);
        Assert.Equal(4, step.ClipSeconds);
        Assert.False(step.HoldsBeforeActing);

        var json = StepsFile.ToJson(StoryReader.Read(typeof(WithAgenda)));

        Assert.Contains("\"agenda\": true", json);
        Assert.Throws<ArgumentOutOfRangeException>(() => Step.Agenda(TimeSpan.FromSeconds(0)));
    }

    /// <summary>
    /// Why: an agenda with no chapter after it would be a heading over nothing, found only after a
    /// recording was paid for. It is refused when the story is read, without a browser.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_agenda_with_no_chapter_after_it_is_refused_when_the_story_is_read()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(AgendaAtTheEnd)));

        Assert.Contains("no chapter follows it", error.Message);
    }

    /// <summary>
    /// Why: the agenda's length is known before planning, so the plan splices it in like any clip —
    /// stretched to its narration — and names it as the agenda, which is how the cut finds the
    /// segment to draw once every chapter's length is known. One render, not two.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_plan_splices_the_agenda_in_like_a_clip_and_names_it()
    {
        var plan = Build(new Dictionary<int, int> { [2] = 6000 });

        var agenda = Assert.Single(plan.Segments, s => s.ClipStep == 2);

        Assert.Equal(FilmPlan.AgendaClip, agenda.Clip);
        Assert.Equal(6000, agenda.DurationMs);
    }

    /// <summary>
    /// Why: the slate lists the chapters after it, each lasting until the next begins — the last
    /// until the film's end before the end slate — so its minutes are the film's real ones. Its own
    /// chapter, and chapters before it, are not "what we will see".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lists_the_chapters_after_it_with_their_real_lengths()
    {
        var plan = Build(new Dictionary<int, int> { [2] = 6000 });

        // Step 1: 0–2000. Agenda: 2000–8000. Step 3 ("Installing"): 8000–10_000. Step 4 ("Using"): 10_000–12_000.
        var items = Agenda.For(plan, Story(), "en", agendaStep: 2, endMs: plan.DurationMs);

        Assert.Equal([new AgendaItem("Installing", 2000), new AgendaItem("Using", 2000)], items);
    }

    /// <summary>
    /// Why: a slate says how long each part takes in a way that reads in every language it can be in.
    /// Seconds under a minute, whole minutes after, never zero.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(0, "1 s")]
    [InlineData(42_400, "42 s")]
    [InlineData(59_400, "59 s")]
    [InlineData(59_600, "1 min")]
    [InlineData(150_000, "3 min")]
    [InlineData(605_000, "10 min")]
    public void Says_how_long_each_part_takes(int ms, string expected)
        => Assert.Equal(expected, Agenda.Length(ms));

    /// <summary>
    /// Why: the heading has to be in the film's language. The project's own wins; Cueline knows
    /// English and Polish; anything else falls back to English rather than to nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Heads_the_slate_in_the_films_language()
    {
        var own = new Dictionary<string, string> { ["de"] = "Was wir sehen" };

        Assert.Equal("Was wir sehen", Agenda.Heading(own, Agenda.DefaultHeadings, "de"));
        Assert.Equal("Co zobaczymy", Agenda.Heading(own, Agenda.DefaultHeadings, "pl"));
        Assert.Equal("What we will see", Agenda.Heading(null, Agenda.DefaultHeadings, "fr"));
    }

    /// <summary>
    /// Why: titles are prose and prose has ampersands; unescaped, a title is cut short at the first one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Escapes_every_title_on_the_slate()
    {
        var html = Agenda.Page("<h1>{heading}</h1><ol>{items}</ol>", "Plan & more", [new AgendaItem("Bed & board <1>", 65_000)], "t", "en");

        Assert.Contains("Plan &amp; more", html);
        Assert.Contains("<span class=\"t\">Bed &amp; board &lt;1&gt;</span>", html);
        Assert.Contains("<span class=\"d\">1 min</span>", html);
    }

    /// <summary>
    /// Why: the complaint about the hand-made agenda — "Part 1 was on one line, Part 2 and
    /// the rest wrapped". In the page Cueline ships, every title sits on one line and in one column as
    /// wide as the longest, in Polish too, and a list too wide for the frame is made smaller instead.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Every_title_stays_on_one_line_in_one_column_as_wide_as_the_longest()
    {
        var html = Agenda.Page(
            Dressing.AgendaTemplate,
            "Co zobaczymy",
            [
                new AgendaItem("Część 1: Instalacja", 42_000),
                new AgendaItem("Część 2: Pierwsza historia, krok po kroku, od pustego folderu do filmu", 180_000),
                new AgendaItem("Część 3: Głosy, języki i wymowa nazw własnych w narracji", 120_000),
                new AgendaItem("Część 4: Wstawki, klipy i przewodnik pisany", 95_000),
            ],
            "Cueline",
            "pl");

        var page = Path.Combine(folder, "agenda.html");
        await File.WriteAllTextAsync(page, html, TestContext.Current.CancellationToken);

        try
        {
            using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync();
            var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1280, Height = 720 } });

            // Paused at the end of every animation, as a frame of the finished slate would be.
            await tab.GotoAsync(Photographer.UrlFor(page));
            await tab.EvaluateAsync("() => document.fonts.ready");
            await tab.EvaluateAsync("() => document.getAnimations().forEach(a => a.finish())");

            // Left edge, width, and how many lines the words take: a range over wrapped text has one
            // rectangle per line.
            var titles = await tab.EvaluateAsync<double[][]>(
                "() => [...document.querySelectorAll('.t')].map(e => { const r = e.getBoundingClientRect(); " +
                "const words = document.createRange(); words.selectNodeContents(e); " +
                "return [r.left, r.width, words.getClientRects().length]; })");
            var slate = await tab.EvaluateAsync<double>("() => document.querySelector('.slate').getBoundingClientRect().width");

            Assert.Equal(4, titles.Length);
            Assert.All(titles, t => Assert.Equal(titles[0][0], t[0], 0.5));
            Assert.All(titles, t => Assert.Equal(titles[0][1], t[1], 0.5));
            Assert.All(titles, t => Assert.Equal(1, t[2]));
            Assert.True(slate <= 1280 * 0.86 + 1, $"The slate is {slate} px wide, wider than the frame allows.");
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
        {
            Assert.Skip("Chromium is not installed for Playwright on this machine.");
        }
    }

    /// <summary>
    /// Why: the end slate is film, so the plan counts it — the encode is cut to the plan's length and
    /// would otherwise cut the slate off. It comes after every take, so it is not lead-in either.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_end_slate_is_counted_in_the_film_and_not_as_lead_in()
    {
        var without = Build(new Dictionary<int, int> { [2] = 6000 });
        var with = Build(new Dictionary<int, int> { [2] = 6000 }, trailMs: 3000);

        Assert.Null(without.TrailMs);
        Assert.Equal(3000, with.TrailMs);
        Assert.Equal(without.DurationMs + 3000, with.DurationMs);
        Assert.Equal(without.Clips.Select(c => c.AtMs), with.Clips.Select(c => c.AtMs));
        Assert.Equal(SlateLeakCheck.Windows(without), SlateLeakCheck.Windows(with));
    }

    /// <summary>
    /// Why: the end slate is joined after the film, mark included, like the card before it; with
    /// both, the film is card, picture, slate — in that order, in one concat.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Joins_the_end_slate_after_the_film_and_after_the_card()
    {
        var plan = new FilmPlan([new FilmSegment(1, 0, 10_000)], [], [], 15_000, TrailMs: 3000);
        var inputs = new Dictionary<int, int> { [1] = 0 };

        var alone = new Cutter(new CutOptions { Outro = new BumperOptions("outro.png", 3000) }).Filters(plan, inputs);
        var both = new Cutter(new CutOptions
        {
            Bumper = new BumperOptions("card.png", 2000),
            Outro = new BumperOptions("outro.png", 3000),
            Watermark = new WatermarkOptions("mark.png", "bottom-right", 0.7, 6, 32),
        }).Filters(plan, inputs);

        Assert.Contains("[1:v]scale=1920:1080", alone);
        Assert.EndsWith("[shown][outro]concat=n=2:v=1:a=0[video]", alone);
        Assert.Contains("[2:v]scale=1920:1080", both);
        Assert.Contains("[3:v]scale=1920:1080", both);
        Assert.Contains("[shown][mark]overlay=main_w-overlay_w-32:main_h-overlay_h-32[marked]", both);
        Assert.EndsWith("[card][marked][outro]concat=n=3:v=1:a=0[video]", both);
    }

    /// <summary>
    /// Why: the end slate says "Made with Cueline" unless the project says otherwise, in the film's
    /// language, and the project's own line wins.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_end_slate_says_made_with_cueline_unless_told_otherwise()
    {
        Assert.Equal("Made with Cueline", Cut.OutroText(new OutroEntry(), "en"));
        Assert.Equal("Zrobione w Cueline", Cut.OutroText(new OutroEntry(), "pl"));
        Assert.Equal("Made with Cueline", Cut.OutroText(new OutroEntry(), "de"));
        Assert.Equal("Gemacht mit Cueline", Cut.OutroText(new OutroEntry { Text = new() { ["de"] = "Gemacht mit Cueline" } }, "de"));
    }

    private sealed class WithAgenda
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Intro").Cue("en", "One."),
            Step.Agenda().Cue("en", "The plan."),
            Step.Still().Chapter("en", "Installing").Cue("en", "Three."),
        ];
    }

    private sealed class AgendaAtTheEnd
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Intro").Cue("en", "One."),
            Step.Agenda(),
        ];
    }

    private static StepsDocument Story()
        => new("1", "story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Intro" },
        [
            new StepEntry(1, "still", Lines("Intro", "One.")),
            new StepEntry(2, "clip", Lines(null, "The plan."), Agenda: true),
            new StepEntry(3, "still", Lines("Installing", "Three.")),
            new StepEntry(4, "still", Lines("Using", "Four.")),
        ]);

    /// <summary>Step 1 for two seconds, the agenda's placeholder at 2000, steps 3 and 4 two seconds each.</summary>
    private static FilmPlan Build(IReadOnlyDictionary<int, int> clipMs, int trailMs = 0)
        => FilmPlan.Build(
            new TimelineDocument("1",
            [
                new TimelineTakeEntry(1, "take.webm", 10_000,
                [
                    new TimelineStepEntry(1, 0, 500, 2000),
                    new TimelineStepEntry(2, 2000, 2000, 2000),
                    new TimelineStepEntry(3, 2000, 2500, 4000),
                    new TimelineStepEntry(4, 4000, 4500, 6000),
                ],
                []),
            ]),
            Story(),
            new VoiceDocument("1", "story", new Dictionary<string, VoiceLanguage>
            {
                ["en"] = new("voice",
                [
                    new VoiceStepEntry(1, 1000, [new VoiceClip("1.wav", 1000)]),
                    new VoiceStepEntry(2, 1000, [new VoiceClip("2.wav", 1000)]),
                    new VoiceStepEntry(3, 1000, [new VoiceClip("3.wav", 1000)]),
                    new VoiceStepEntry(4, 1000, [new VoiceClip("4.wav", 1000)]),
                ]),
            }, new Dictionary<string, int>()),
            "en",
            400,
            clipMs: clipMs,
            trailMs: trailMs);

    private static Dictionary<string, LineEntry> Lines(string? chapter, string text) => new() { ["en"] = new LineEntry(chapter, [text]) };
}
