using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Cli.Commands;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// Covering data in the picture: what a story and look.redact ask for, when it is handed to the scene,
/// and what the render report says.
/// </summary>
public sealed class RedactionTests : IDisposable
{
    private readonly TempFolder root = new();

    public void Dispose() => root.Dispose();

    /// <summary>
    /// Why: redaction is off by default — a project that says nothing covers nothing and its films stay
    /// exactly what they were.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Covers_nothing_unless_the_project_asks()
    {
        Assert.Null(new ProjectConfig().Look.Redact);
        Assert.Null(RedactLook.From(null));
    }

    /// <summary>
    /// Why: look.redact names a style, a colour, selectors and patterns; a style or colour that means
    /// nothing, or a pattern that is no regular expression, stops the run when the project is read —
    /// not halfway through a recording, where the page would quietly cover nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_look_redact_and_refuses_what_cannot_mean_anything()
    {
        var look = RedactLook.From(new RedactEntry
        {
            Selectors = ["[data-secret]", " [data-secret] ", ""],
            Patterns = ["email", "INV-[0-9]{6}"],
            Style = "Blur",
            Color = "#ABC",
        })!;

        Assert.Equal(RedactLook.Blur, look.Style);
        Assert.Equal("#aabbcc", look.Color);
        Assert.Equal(["[data-secret]"], look.Selectors);
        Assert.True(look.CoversAnything);

        Assert.Throws<CuelineException>(() => RedactLook.From(new RedactEntry { Style = "pixelate" }));
        Assert.Throws<CuelineException>(() => RedactLook.From(new RedactEntry { Color = "red" }));
        Assert.Throws<CuelineException>(() => RedactLook.From(new RedactEntry { Patterns = ["(unclosed"] }));
        Assert.Throws<CuelineException>(() => Redaction.Text("[a-"));
    }

    /// <summary>
    /// Why: the presets are what "e-mail" and "token" mean to the page; each has to find what it is named
    /// after and leave ordinary prose alone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("email", "Write to anna.nowak+test@example.co.uk today", "anna.nowak+test@example.co.uk")]
    [InlineData("token", "Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl", "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl")]
    [InlineData("token", "key sk_live_4eC39HqLyjWDarjtT1zdp7dcAbCdEfGh end", "sk_live_4eC39HqLyjWDarjtT1zdp7dcAbCdEfGh")]
    [InlineData("iban", "Konto PL61 1090 1014 0000 0712 1981 2874.", "PL61 1090 1014 0000 0712 1981 2874")]
    [InlineData("card", "Card 4111 1111 1111 1111 on file", "4111 1111 1111 1111")]
    public void Finds_what_each_preset_is_named_after(string preset, string text, string found)
    {
        var match = Regex.Match(text, RedactLook.Expression(preset));

        Assert.True(match.Success);
        Assert.Equal(found, match.Value);
        Assert.DoesNotMatch(RedactLook.Expression(preset), "Open the calendar and pick a date.");
    }

    /// <summary>
    /// Why: the step that makes data appear is usually the one that asks for it to be covered, so the
    /// cover is handed to the scene before the step acts — and whether or not the step runs, because a
    /// cover is a promise about what the film will not show.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Hands_a_step_s_cover_to_the_scene_before_it_acts_even_when_it_is_skipped()
    {
        var scene = new CoveringScene();
        var events = scene.Events;

        await scene.PlayAsync(
        [
            Step.Do(() => { events.Add("act 1"); return Task.CompletedTask; }).Redact(Redaction.Selector("#a")),
            Step.Do(() => { events.Add("act 2"); return Task.CompletedTask; }).Redact(Redaction.Selector("#b")).When(() => false),
        ]);

        Assert.Equal(["cover #a", "act 1", "cover #b"], events);
    }

    /// <summary>
    /// Why: a part played off camera — a sign-in — leaves its data on screen after the cut, so what it
    /// covers on camera it covers off camera too.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_off_camera_what_a_part_covers_on_camera()
    {
        var scene = new CoveringScene();
        var signIn = new[] { Step.Do(() => Task.CompletedTask).Redact(Redaction.Text("email")) };

        await scene.PlayAsync([Step.OffCamera(signIn), Step.Still()]);

        Assert.Equal(["cover email"], scene.Events);
    }

    /// <summary>
    /// Why: a scene that cannot cover anything must say so — a film published because its data was meant
    /// to be covered, and was not, is the failure redaction exists to prevent.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_to_play_a_cover_on_a_scene_that_cannot_draw_one()
    {
        var refused = await Assert.ThrowsAsync<CuelineException>(
            () => new PagelessStage().PlayAsync([Step.Still().Redact(Redaction.Selector("#a"))]));

        Assert.Contains("cannot cover anything", refused.Message);
    }

    /// <summary>
    /// Why: the render report says how many places were covered, so a film recorded on near-real data
    /// shows how much was hidden before anyone publishes it — and warns when covering was asked for and
    /// nothing turned up, which is how a renamed field leaks.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reports_how_many_places_were_covered_and_warns_about_none()
    {
        using var said = new StringWriter();

        Cut.ReportRedactions(root, "en", said);
        Assert.Equal(string.Empty, said.ToString());

        RedactionsFile.Write(7, root);
        Cut.ReportRedactions(root, "en", said);
        Assert.Contains("redacted en     7 place(s) covered", said.ToString());

        RedactionsFile.Write(0, root);
        Cut.ReportRedactions(root, "pl", said);
        Assert.Contains("WARNING: redaction pl: nothing was covered", said.ToString());
    }

    /// <summary>
    /// Why: a selector the page cannot read covers nothing while others do, so the render report must name
    /// each one and where it was written.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Warns_about_each_selector_the_page_could_not_read()
    {
        using var said = new StringWriter();

        RedactionsFile.Write(2, root, [new UnreadSelector("p[a", "step 2"), new UnreadSelector("p[b", RedactionOrigin.Project)]);
        Cut.ReportRedactions(root, "en", said);

        Assert.Contains("WARNING: redaction en: the page cannot read the selector \"p[a\" (step 2)", said.ToString());
        Assert.Contains($"the selector \"p[b\" ({RedactionOrigin.Project})", said.ToString());
        Assert.Contains("2 place(s) covered", said.ToString());
    }

    /// <summary>
    /// Why: anchors are what links into the guide are made of, so a step's name is checked when the story
    /// is read: kebab case, unique in the story, and never what an unnamed step's number looks like.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Checks_a_step_s_anchor_when_the_story_is_read()
    {
        Assert.Equal("export-csv", Step.Do(() => Task.CompletedTask).Anchor("export-csv").AnchorId);
        Assert.Throws<ArgumentException>(() => Step.Still().Anchor("Export CSV"));
        Assert.Throws<InvalidOperationException>(() => Step.OffCamera(() => Task.CompletedTask).Anchor("setup"));

        Assert.Contains("both anchored", Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TwiceAnchored))).Message);
        Assert.Contains("number is written", Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(AnchoredAsANumber))).Message);
    }

    /// <summary>
    /// Why: steps.json is compared byte for byte by the conformance suite; a step's anchor is written only
    /// when the story names one, so every story without one writes exactly the file it always did.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_an_anchor_into_steps_json_only_when_a_step_has_one()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(OneAnchor)));

        Assert.Contains("\"anchor\": \"export-csv\"", json);
        Assert.Single(Regex.Matches(json, "\"anchor\""));
    }

    /// <summary>
    /// Why: a control is photographed on its own beside the screen it is on, with room round it, and not
    /// at all when it is most of the screen — the same rule a film's guide crops by.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Crops_a_still_to_the_control_with_room_round_it()
    {
        Assert.Equal(new Mark(270, 170, 180, 100), ControlCrop.For([new Mark(300, 200, 120, 40)], 1280, 720));
        Assert.Equal(new Mark(0, 0, 54, 44), ControlCrop.For([new Mark(0, 0, 30, 20)], 1280, 720));
        Assert.Null(ControlCrop.For([], 1280, 720));
        Assert.Null(ControlCrop.For([new Mark(0, 0, 1200, 700)], 1280, 720));
    }

    /// <summary>
    /// Why: a frames-only run photographs each step once its action has settled — after its hold — hands
    /// the photographer the boxes the step touched, and does not then wait the hold out a second time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Takes_a_step_s_still_after_its_hold_with_the_boxes_it_touched()
    {
        var scene = new CoveringScene();
        var taken = new List<(int Step, int Marks)>();
        var started = DateTime.UtcNow;

        var timeline = await scene.PlayAsync(
            [
                Step.Do(() => { scene.Marks.Note(10, 20, 30, 40); return Task.CompletedTask; }).Hold(TimeSpan.FromMilliseconds(200)),
                Step.Clip("intro.mp4"),
            ],
            new PlayOptions
            {
                TakeStill = (n, marks) =>
                {
                    taken.Add((n, marks.Count));
                    return Task.FromResult(new StepStill($"stills/step-{n:00}.png"));
                },
            });

        var elapsed = DateTime.UtcNow - started;

        Assert.Equal([(1, 1)], taken);
        Assert.Equal("stills/step-01.png", timeline.Steps[0].Still?.File);
        Assert.Null(timeline.Steps[1].Still);
        Assert.Contains("refresh", scene.Events);
        Assert.Single(timeline.Steps[0].Marks);
        Assert.InRange(elapsed.TotalMilliseconds, 450, 2000);
        Assert.Contains("\"file\": \"stills/step-01.png\"", StillsFile.ToJson(timeline));
    }

    private sealed class CoveringScene : IPlaywrightStage
    {
        public List<string> Events { get; } = [];

        public IPage Page => throw new InvalidOperationException("No page here.");

        public Tempo Tempo { get; } = Tempo.Human with { PauseAfterStep = TimeSpan.Zero };

        public ICursor Cursor => ICursor.Hidden;

        public IPlaywrightLook Look => IPlaywrightLook.Hidden;

        public Marks Marks { get; } = new();

        public IDisposable Hurry() => new Nothing();

        public Task RedactAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
        {
            Events.AddRange(redactions.Select(r => $"cover {r.Value}"));
            return Task.CompletedTask;
        }

        public Task RefreshRedactionAsync(CancellationToken cancellationToken = default)
        {
            Events.Add("refresh");
            return Task.CompletedTask;
        }

        private sealed class Nothing : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }

    private sealed class TwiceAnchored
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still().Cue("en", "One.").Anchor("same"),
            Step.Still().Cue("en", "Two.").Anchor("same"),
        ];
    }

    private sealed class AnchoredAsANumber
    {
        public IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.").Anchor("step-2")];
    }

    private sealed class OneAnchor
    {
        public IEnumerable<Step> Story() =>
        [
            Step.Still().Cue("en", "One."),
            Step.Still().Cue("en", "Two.").Anchor("export-csv"),
        ];
    }
}
