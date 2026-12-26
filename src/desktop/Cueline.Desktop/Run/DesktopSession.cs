using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// One run of a desktop application: started, its window found and put in place, recorded take by
/// take, and closed.
/// <para>
/// The same shape as the browser's session, so the renderer cannot tell them apart: a clock that
/// starts with the run, one video file per take, and a clapperboard at the head of each take that
/// ties the run's clock to the file's.
/// </para>
/// </summary>
public sealed partial class DesktopSession : IStorySession<IDesktopStage>
{
    private readonly DesktopOptions _options;
    private readonly TakeLog _log = new();
    private DesktopStage? _stage;
    private Recorder? _recorder;

    /// <summary>What the film shows instead of the desktop when no window of the application covers it.</summary>
    private Card? _backdrop;

    /// <summary>What watches the picture for windows that do not belong in it, while a take is recorded.</summary>
    private FrameGuard? _guard;
    private GuardWatch? _watch;

    /// <summary>Every take's recording, kept so a stopped run can throw all of them away.</summary>
    private readonly List<string> _recorded = [];

    private string? _interruption;
    private int _closed;

    private DesktopSession(DesktopOptions options) => _options = options;

    /// <summary>When the run's clock started. Every time in the timeline is measured from here.</summary>
    public DateTimeOffset RecordingStartedAt => _log.StartedAt;

    /// <summary>The scene the story is played on.</summary>
    public IDesktopStage Stage => _stage ?? throw new CuelineException("The application is not open.");

    /// <summary>Every take recorded so far, the open one excluded.</summary>
    public IReadOnlyList<Take> Takes => _log.Takes;

    /// <summary>Whether anything is being filmed.</summary>
    public bool Filming => _options.VideoDirectory is not null;

    bool IStorySession<IDesktopStage>.Filmed => Filming;

    Task<bool> IStorySession<IDesktopStage>.PhotographAsync(string path) => TryPhotographAsync(path);

    /// <summary>
    /// Whether this run photographs each step for the guide instead of being filmed — a frames-only
    /// run (<see cref="StoryOptions.FramesFolder"/>). Drawn like a film — covers, backdrop, light,
    /// click ring, the frame guard watching — with nothing recorded and no clapperboard.
    /// </summary>
    public bool Photographing => _options.FramesFolder is not null && !Filming;

    /// <summary>Whether the picture is composed as a film's is: filmed, or photographed for the guide.</summary>
    private bool Composed => Filming || Photographing;

    /// <summary>
    /// Why the frame guard stopped the recording, or <c>null</c> when it did not. Once set, every
    /// recording of the run is deleted when it closes and no timeline is written.
    /// </summary>
    public string? Interruption => Volatile.Read(ref _interruption);

    /// <summary>Starts the application and, when filming, the first take.</summary>
    public static async Task<DesktopSession> StartAsync(DesktopOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(options.Launch))
            throw new CuelineException("Nothing to open. Set Launch in the story's DesktopOptions — for example @\"C:\\Tools\\MyApp.exe\".");

        // Physical pixels everywhere. Without it, on a scaled display, UI Automation reports one set of
        // coordinates, ffmpeg records another, and every click lands beside its button.
        Native.SetProcessDpiAwarenessContext(Native.PerMonitorAwareV2);

        var session = new DesktopSession(options);

        await session.OpenAsync(cancellationToken);

        return session;
    }

    /// <summary>Plays the story on this session's scene, with the timeline measured from the run's start.</summary>
    public Task<Timeline> PlayAsync(IEnumerable<Step> story, PlayOptions? options = null, CancellationToken cancellationToken = default)
        => Stage.PlayAsync(story, _log.Stamped(options), cancellationToken: cancellationToken);

    /// <summary>
    /// Closes this take and opens the next one: the application is restarted, so it starts from
    /// nothing — no document open, no setting changed. Call it from inside <c>Step.OffCamera</c>.
    /// </summary>
    public async Task NewTakeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await CloseTakeAsync();

        // A stopped run records nothing more: the story is told why at its next step.
        if (Interruption is { } why)
            throw FrameGuardStop.Because(why);

        await OpenAsync(cancellationToken);
    }

    /// <summary>Stops recording and closes the application.</summary>
    public async ValueTask DisposeAsync()
    {
        // Once only: a second close would add a take that never was and close the window again.
        if (Interlocked.Exchange(ref _closed, 1) != 0)
            return;

        try
        {
            await CloseTakeAsync();
        }
        finally
        {
            // Never left behind: a topmost cover would sit over every later desktop story.
            _stage?.Redactor?.Dispose();

            // Nor a recording: a take that failed to close still stops its ffmpeg.
            if (_recorder is not null)
            {
                _recorder.Abort();
                await _recorder.DisposeAsync();
                _recorder = null;
            }
        }
    }

    // The shell looks in the current folder before the PATH, so a bare name is found here first. What is
    // in the working folder the options name, or nowhere on the PATH (an App Paths entry), is the shell's.
    private static string LaunchFile(DesktopOptions options)
    {
        var launch = options.Launch!;

        if (!ProgramStart.IsBareName(launch)
            || (options.WorkingDirectory is { Length: > 0 } folder && File.Exists(Path.Combine(folder, launch))))
            return launch;

        return ProgramStart.Locate(launch) ?? launch;
    }

    private async Task OpenAsync(CancellationToken cancellationToken)
    {
        _log.Begin();

        try
        {
            // No process back is no failure: the shell may hand the start to an instance already running.
            Process.Start(new ProcessStartInfo(LaunchFile(_options), _options.Arguments ?? string.Empty)
            {
                UseShellExecute = true,
                WorkingDirectory = StartIn(_options) ?? string.Empty,
            })?.Dispose();
        }
        catch (Win32Exception ex)
        {
            throw new CuelineException(
                ProgramStart.IsMissing(ex)
                    ? $"'{_options.Launch}' could not be started: there is no such program. Check Launch in the desktop options."
                    : $"'{_options.Launch}' could not be started: {ex.Message}",
                ex);
        }

        var window = FindWindow();
        var origin = Place(window);

        if (_stage is null)
        {
            // The ring only where there is a picture for it to be in.
            _stage = new DesktopStage(window, origin, Size, _options.Tempo, Composed ? _options.Click : null);

            // Covers whenever the picture leaves the run — a film, the guide's stills, or the picture
            // beside failure.json on a measuring run. A plain test run shows nobody anything.
            if (Composed || RunFiles.ReportsFailure)
                await StartRedactionAsync(_stage);
        }
        else
        {
            _stage.MoveTo(window, origin);
        }

        if (!Composed)
            return;

        var (width, height) = Size;

        _backdrop = Card.Behind(new IntPtr(window.Current.NativeWindowHandle), origin.X, origin.Y, width, height, BackdropColor);

        if (Photographing)
        {
            try
            {
                // No clapperboard: nothing is recorded, so there is no clock to tie to a file.
                Light(window, origin, width, height);
            }
            catch
            {
                await AbandonTakeAsync();
                throw;
            }

            return;
        }

        try
        {
            _recorder = Recorder.Start(
                _options.Ffmpeg,
                _options.VideoDirectory!,
                TakeFiles.Numbered(_log.Takes.Count + 1),
                origin.X,
                origin.Y,
                width,
                height,
                _options.Fps ?? ScreencastRecording.DefaultFps);

            await ClapAndWatchAsync(window, origin, width, height, cancellationToken);
        }
        catch
        {
            // Nobody gets a session to dispose when opening fails, so nothing may be left running:
            // ffmpeg would go on filming the screen after the test has ended, and the backdrop would
            // stay on top of the desktop (ffmpeg missing is a first run's usual failure).
            await AbandonTakeAsync();
            throw;
        }
    }

    /// <summary>Holds up the clapperboard, then starts the frame guard and the light.</summary>
    private async Task ClapAndWatchAsync(
        AutomationElement window, (int X, int Y) origin, int width, int height, CancellationToken cancellationToken)
    {
        using (Card.Show(origin.X, origin.Y, width, height, SlateCard.Rgb))
        {
            await Task.Delay(_options.SlateHold, cancellationToken);
        }

        // Two refreshes of a 60 Hz display, so the card's removal is composed before the reading.
        await Task.Delay(SlateGoneAfterMs, cancellationToken);

        _log.SlateEndedAtMs = _log.NowMs;

        // From the moment the card is down, until the take closes: before that, the card covers the
        // picture, and nothing else could be seen in it anyway.
        Light(window, origin, width, height);

        // Room between the card and the first step, so the film — which begins at the first step —
        // cannot open on a frame of magenta however the story starts. Cut away with the rest of the
        // pre-roll. The same pause, for the same reason, as in a browser.
        await Task.Delay(SlateCard.SettleAfterMs, cancellationToken);
    }

    /// <summary>Starts the frame guard over the picture, then puts the light over it.</summary>
    private void Light(AutomationElement window, (int X, int Y) origin, int width, int height)
    {
        Watch(window, origin, width, height);

        _stage!.Look = new DesktopLook(_options.Highlight ?? Highlights.Default, origin.X, origin.Y, width, height, _options.Outline);
    }

    /// <summary>Stops and throws away everything a take that failed to open had started.</summary>
    private async Task AbandonTakeAsync()
    {
        _watch?.Dispose();
        _watch = null;
        _guard = null;

        _stage?.Look?.Dispose();

        if (_stage is not null)
            _stage.Look = null;

        if (_recorder is { } started)
        {
            _recorder = null;
            started.Abort();
            await started.DisposeAsync();
        }

        _backdrop?.Dispose();
        _backdrop = null;
    }

    /// <summary>Deletes a file, and says nothing when it cannot: a file still held is not worth hiding the real error for.</summary>
    internal static bool TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// How many of the things asked to be covered were covered, or <c>null</c> when nothing was asked
    /// to be. See <see cref="Redaction"/>.
    /// <para>
    /// A project that asks only for selectors or patterns, which a desktop film cannot use, counts as having
    /// asked and covered nothing, so its report says so instead of staying silent.
    /// </para>
    /// </summary>
    public int? RedactedPlaces => _stage is null
        ? null
        : _stage.Redactor?.Places ?? (IgnoredLookWarnings(_options.Redact).Count > 0 ? 0 : null);

    IReadOnlyList<Artifacts.UnreadSelector> IStorySession<IDesktopStage>.MissingControls => _stage?.Redactor?.Missing ?? [];

    IReadOnlyList<string> IStorySession<IDesktopStage>.RedactionWarnings => _stage is null ? [] : IgnoredLookWarnings(_options.Redact);

    /// <summary>
    /// What a project's <c>look.redact</c> asks for that a desktop film cannot do, each in a sentence: selectors and
    /// patterns are read in a web page, and a desktop film covers controls by automation id only.
    /// </summary>
    internal static IReadOnlyList<string> IgnoredLookWarnings(RedactLook? look)
    {
        if (look is null)
            return [];

        List<string> warnings = [];

        if (look.Selectors.Count > 0)
        {
            warnings.Add(
                $"look.redact.selectors in cueline.json ({Quoted(look.Selectors)}) do not apply to desktop films, so they covered " +
                "nothing; a desktop film covers controls named in look.redact.automationIds only. Check the film before publishing it.");
        }

        if (look.Patterns.Count > 0)
        {
            warnings.Add(
                $"look.redact.patterns in cueline.json ({Quoted(look.Patterns)}) do not apply to desktop films, so they covered " +
                "nothing; a desktop film covers controls named in look.redact.automationIds only. Check the film before publishing it.");
        }

        return warnings;

        static string Quoted(IEnumerable<string> values) => string.Join(", ", values.Select(v => $"\"{v}\""));
    }

    private async Task StartRedactionAsync(DesktopStage scene)
    {
        var (width, height) = Size;

        scene.Redactor = new DesktopRedactor(() => scene.Window, () => scene.Origin, width, height, _options.Redact);

        if (_options.Redact is { AutomationIds.Count: > 0 } look)
            await scene.Redactor.AddAsync(
                [.. look.AutomationIds.Select(Redaction.AutomationId)], from: "look.redact.automationIds in cueline.json");
    }

    /// <summary>How long after the card's window is closed it is taken to be off the screen: two 60 Hz refreshes.</summary>
    private const int SlateGoneAfterMs = 34;

    private async Task CloseTakeAsync()
    {
        if (_stage is null)
            return;

        string? video = null;

        // The guard first: what happens while the take closes is not filmed into anything kept.
        _watch?.Dispose();
        _watch = null;

        var intrusions = _guard?.Intrusions is { Count: > 0 } seen ? seen : null;

        _guard = null;

        _stage.Look?.Dispose();
        _stage.Look = null;

        // A recording ffmpeg did not finish is said once the take is closed, so nothing of the take
        // is left on screen behind the error; the broken file is not handed to the cut.
        ExceptionDispatchInfo? failed = null;

        if (_recorder is { } stopping)
        {
            _recorder = null;

            try
            {
                await stopping.DisposeAsync();
                video = stopping.Path;
                _recorded.Add(video);
            }
            catch (CuelineException ex)
            {
                failed = ExceptionDispatchInfo.Capture(ex);
            }
        }

        // A frames-only take has a backdrop and no recorder: it goes with the take either way.
        _backdrop?.Dispose();
        _backdrop = null;

        _log.Close(video, _log.NowMs, intrusions);

        if (_options.CloseOnExit)
            Close(_stage.Window);

        // Nothing of a stopped run may reach a film: the take that was stopped is already gone, and
        // the ones before it would only be cut into a film with a hole where the stopped one was.
        if (Interruption is { } why)
        {
            var kept = _recorded.Where(file => !TryDelete(file)).ToList();

            if (kept.Count > 0)
                Volatile.Write(ref _interruption, $"{why} These recordings could not be deleted and must not be used: {string.Join(", ", kept)}.");
        }

        failed?.Throw();
    }
}
