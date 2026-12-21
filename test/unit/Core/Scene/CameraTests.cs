namespace Cueline.Tests;

/// <summary>
/// The camera's order of work, without a browser or a desktop: a scene and a target that only write
/// down what they were asked to do.
/// <para>
/// The order is what every film depends on — measured after the element is in view, the box kept
/// for the close-up, the light before the travel, the real click between the drawn press and release.
/// One camera serves page objects, <c>OnCamera</c> and the desktop, so a change here changes every film.
/// </para>
/// </summary>
public sealed class CameraTests
{
    /// <summary>
    /// Why: the exact sequence of a click is what makes a recording look like a person clicking.
    /// One camera serves page objects, OnCamera and the desktop, so a change here changes every film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_click_waits_frames_marks_lights_travels_and_clicks_between_press_and_release()
    {
        var scene = new RecordingScene();
        var target = new RecordingTarget(scene.Log, new TargetBox(100, 200, 40, 20));

        await new Camera(scene).ClickAsync(target);

        Assert.Equal(
            [
                "ready", "frame", "note 100,200 40x20", "light",
                "cursor move 120,210 in 400 ms", "pointer move 120,210",
                "cursor press", "pointer click 120,210", "cursor release",
            ],
            scene.Log);
    }

    /// <summary>
    /// Why: pointing is the "look at this" gesture — the same travel as a click, and nothing pressed.
    /// A point that clicked would do something the narration did not announce.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Pointing_travels_there_and_presses_nothing()
    {
        var scene = new RecordingScene();
        var target = new RecordingTarget(scene.Log, new TargetBox(10, 10, 20, 20));

        await new Camera(scene).PointAtAsync(target);

        Assert.Equal(
            ["frame", "note 10,10 20x20", "light", "cursor move 20,20 in 400 ms", "pointer move 20,20"],
            scene.Log);
    }

    /// <summary>
    /// Why: typing is the only way a field is filled on camera, and it starts with the click that
    /// shows the viewer where. Fill is the same with the field emptied between the two.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Typing_clicks_first_and_filling_empties_the_field_between_click_and_typing()
    {
        var typed = new RecordingScene();
        await new Camera(typed).TypeAsync(new RecordingTarget(typed.Log, new TargetBox(0, 0, 10, 10)), "Ada");

        var filled = new RecordingScene();
        await new Camera(filled).FillAsync(new RecordingTarget(filled.Log, new TargetBox(0, 0, 10, 10)), "Ada");

        Assert.Equal(["cursor release", "type Ada"], typed.Log[^2..]);
        Assert.Equal(["cursor release", "clear", "type Ada"], filled.Log[^3..]);
        Assert.Equal("ready", typed.Log[0]);
        Assert.Equal("ready", filled.Log[0]);
    }

    /// <summary>
    /// Why: a mark is the box a close-up, an inset and the guide are framed on. Marking without
    /// pointing has to leave the cursor where it is — the step is about reading, not touching.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Marking_keeps_the_box_and_moves_nothing()
    {
        var scene = new RecordingScene();

        await new Camera(scene).MarkAsync(new RecordingTarget(scene.Log, new TargetBox(5, 6, 7, 8)));

        Assert.Equal(["frame"], scene.Log);
        Assert.Equal(new Mark(5, 6, 7, 8), Assert.Single(scene.Marks.Take()));
    }

    /// <summary>
    /// Why: a browser works the middle of a box out in single precision, and the camera must send the
    /// cursor where the target says rather than redo the sum — otherwise the same story films the
    /// cursor a fraction of a pixel off from what it did before the camera existed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_cursor_goes_to_the_centre_the_target_worked_out()
    {
        var scene = new RecordingScene();
        var box = new TargetBox(0, 0, 100, 100) { Centre = (12.5, 7.25) };

        await new Camera(scene).PointAtAsync(new RecordingTarget(scene.Log, box));

        Assert.Contains("cursor move 12.5,7.25 in 400 ms", scene.Log);
    }

    /// <summary>
    /// Why: a story is read without a browser, and a page object built then may be handed the camera.
    /// Taking the camera from the stand-in stage must not reach for the stage that does not exist yet
    /// — and once the run plays, and again after a new take, the same camera must film the stage the
    /// run is on now.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_camera_taken_while_the_story_is_read_films_whatever_stage_the_run_is_on()
    {
        IPlaywrightStage? real = null;
        var understudy = new PlaywrightUnderstudy(() => real ?? throw new InvalidOperationException("No browser yet."));

        var camera = understudy.Camera;

        var first = new PagelessStage();
        real = first;
        await camera.MarkAsync(new RecordingTarget([], new TargetBox(1, 1, 10, 10)));

        var second = new PagelessStage();
        real = second;
        await camera.MarkAsync(new RecordingTarget([], new TargetBox(2, 2, 20, 20)));

        Assert.Equal(new Mark(1, 1, 10, 10), Assert.Single(first.Marks.Take()));
        Assert.Equal(new Mark(2, 2, 20, 20), Assert.Single(second.Marks.Take()));
    }

    /// <summary>
    /// Why: IPlaywrightStage and IScene are public, and somebody's own stage written before the camera existed
    /// has to keep compiling and get a working camera. The default answers with one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_scene_written_before_the_camera_still_has_one()
    {
        IScene scene = new PagelessStage();

        await scene.Camera.MarkAsync(new RecordingTarget([], new TargetBox(1, 2, 3, 4)));

        Assert.Equal(new Mark(1, 2, 3, 4), Assert.Single(scene.Marks.Take()));
    }

    /// <summary>
    /// Why: a shot nobody made with OnCamera — a default value in a field — has no camera, and has to
    /// say so in words rather than with a null reference nobody can place.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_shot_with_no_camera_says_how_to_make_one()
    {
        var shot = default(CameraShot);

        var failure = await Assert.ThrowsAsync<CuelineException>(() => shot.ClickAsync());

        Assert.Contains("OnCamera", failure.Message);
    }

    private sealed class RecordingScene : IScene
    {
        public List<string> Log { get; } = [];

        public Tempo Tempo => Tempo.Human;

        public ICursor Cursor => new RecordingCursor(Log);

        public Marks Marks { get; } = new();

        public IDisposable Hurry() => throw new NotSupportedException();

        public Task ReleaseLookAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingCursor(List<string> log) : ICursor
    {
        public Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default) => Write($"cursor move {N(x)},{N(y)} in {(int)duration.TotalMilliseconds} ms");

        public Task PressAsync(CancellationToken cancellationToken = default) => Write("cursor press");

        public Task ReleaseAsync(CancellationToken cancellationToken = default) => Write("cursor release");

        private Task Write(string line)
        {
            log.Add(line);
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// A target that logs what it is asked for. When asked to light, it first logs the box the camera
    /// has noted so far — read back from the scene's marks — so the log shows the box was kept between
    /// framing and lighting.
    /// </summary>
    private sealed class RecordingTarget(List<string> log, TargetBox box) : ICameraTarget
    {
        public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => Write("ready");

        public Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default)
        {
            log.Add("frame");
            return Task.FromResult(box);
        }

        public Task LightAsync(IScene scene, CancellationToken cancellationToken = default)
        {
            NoteSeen(scene);
            return Write("light");
        }

        public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Write($"pointer move {N(x)},{N(y)}");

        public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Write($"pointer click {N(x)},{N(y)}");

        public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default) => Write("clear");

        public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default) => Write($"type {text}");

        /// <summary>Logs, and takes, what has been noted: a note made after the light would be missing.</summary>
        private void NoteSeen(IScene scene)
        {
            foreach (var mark in scene.Marks.Take())
                log.Add($"note {mark.X},{mark.Y} {mark.Width}x{mark.Height}");
        }

        private Task Write(string line)
        {
            log.Add(line);
            return Task.CompletedTask;
        }
    }

    private static string N(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
