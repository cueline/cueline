using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// The frame guard of a desktop recording, on a made-up screen: which windows over the picture are
/// intruders and which belong there, what each mode does about them, and how the run, the timeline
/// and the render say so. The real screen is tested in Cueline.Desktop.Tests.
/// </summary>
public sealed class FrameGuardTests
{
    private const int Self = 100;
    private const int App = 200;
    private static readonly PixelRect Picture = new(40, 40, 1280, 800);

    private readonly FakeScreen screen = new();
    private int now;
    private bool offCamera;

    /// <summary>
    /// Why: the whole point of the guard — a program's window that comes up over the recorded picture
    /// is in the film, and in "fail" mode the run must stop the first time it is seen, naming the
    /// window and the program in plain words, with the moment it appeared.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_foreign_window_over_the_picture_stops_the_run_naming_it_and_when()
    {
        var guard = Guard(FrameGuardMode.Fail);
        Intrusion? faulted = null;
        guard.Faulted += i => faulted = i;

        Assert.Empty(guard.Check());

        now = 12_400;
        screen.Windows.Add(Teams());

        var found = guard.Check();

        Assert.Single(found);
        Assert.NotNull(faulted);
        Assert.Same(faulted, guard.Fault);
        Assert.Equal("Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:12", faulted.Describe());

        // Stopped is stopped: nothing more is reported, and the fault is raised once.
        screen.Windows.Add(Foreign(3, "Outlook", "olk.exe"));
        Assert.Empty(guard.Check());
    }

    /// <summary>
    /// Why: the guard must never stop a film for what belongs in it — the windows of the story's own
    /// process (Cueline's clapperboard, click ring and light, and a board the story lays over the
    /// picture itself, as a desktop example does), and the application's menus, tooltips and dialogs,
    /// whichever of its processes draws them: the one named in the options, one that owns the dialog,
    /// or a helper the application started. A guard that cried wolf would be switched off.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cueline_and_the_application_under_test_are_never_intruders()
    {
        var guard = Guard(FrameGuardMode.Fail);

        screen.Windows.AddRange(
        [
            new ScreenWindow(1, Self, "testhost.exe", "CuelineLight", string.Empty, Picture),
            new ScreenWindow(2, Self, "testhost.exe", "CuelineRipple", string.Empty, new PixelRect(300, 300, 64, 64)),
            new ScreenWindow(6, Self, "testhost.exe", "WindowsForms10.Window.8.app.0.1", "Scene board", Picture),
            new ScreenWindow(3, App, "app.exe", "#32768", string.Empty, new PixelRect(100, 100, 200, 300)),
            new ScreenWindow(4, 300, "dialoghost.exe", "#32770", "Save as", new PixelRect(200, 200, 400, 300)) { OwnerProcessId = App },
            new ScreenWindow(5, 400, "helper.exe", "HwndWrapper", "Preview", new PixelRect(200, 200, 400, 300)) { Ancestors = [350, App, 1] },
        ]);

        Assert.Empty(guard.Check());
        Assert.Null(guard.Fault);
    }

    /// <summary>
    /// Why: a story may start a program of its own to show something beside the application — a
    /// browser with its developer tools open, say. That program's windows are the story's, as much as
    /// a board it draws itself, and stopping the film for them would make such a scene impossible.
    /// </summary>
    [Fact]
    public void A_program_the_story_starts_is_not_an_intruder()
    {
        var guard = Guard(FrameGuardMode.Fail);

        screen.Windows.Add(new ScreenWindow(7, 700, "chrome.exe", "Chrome_WidgetWin_1", "Untitled - Google Chrome", Picture) { Ancestors = [Self, 4] });

        Assert.Empty(guard.Check());
        Assert.Null(guard.Fault);
    }

    /// <summary>
    /// Why: a window nobody can see is not in the film — hidden, cloaked by the compositor (how
    /// Windows keeps the start menu and a dismissed notification around), minimised, fully
    /// transparent, a click-through overlay (a graphics driver's), or simply beside the picture.
    /// Counting any of them would stop recordings for nothing on ordinary machines.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Windows_nobody_can_see_in_the_picture_are_not_intruders()
    {
        var guard = Guard(FrameGuardMode.Fail);

        screen.Windows.AddRange(
        [
            Foreign(1, "Hidden") with { Visible = false },
            Foreign(2, "Start") with { Cloaked = true },
            Foreign(3, "Minimised") with { Minimized = true },
            Foreign(4, "Faded") with { Alpha = 0 },
            Foreign(5, "NVIDIA GeForce Overlay") with { ClickThroughOverlay = true },
            Foreign(6, "Beside") with { Bounds = new PixelRect(1320, 40, 400, 400) },
        ]);

        Assert.Empty(guard.Check());

        // The control: the same window, seen, is an intruder.
        screen.Windows.Add(Foreign(8, "Seen"));
        Assert.Single(guard.Check());
    }

    /// <summary>
    /// Why: "warn" keeps recording and keeps count — every window, once while it stays, again each
    /// time it comes back (Windows reuses one window for every notification), each with its own
    /// moment — so the render can name them all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Warn_keeps_recording_and_lists_every_appearance_with_its_moment()
    {
        var guard = Guard(FrameGuardMode.Warn);
        var toast = Toast();

        now = 3_000;
        screen.Windows.Add(toast);
        guard.Check();

        now = 4_000;
        guard.Check();

        now = 5_000;
        screen.Windows.Clear();
        guard.Check();

        now = 61_500;
        screen.Windows.Add(toast);
        guard.Check();

        Assert.Null(guard.Fault);
        Assert.Equal([3_000, 61_500], guard.Intrusions.Select(i => i.AtMs));
        Assert.All(guard.Intrusions, i => Assert.True(i.Notification));
        Assert.Equal(
            "A notification ('New notification', ShellExperienceHost.exe) appeared over the recording at 01:01",
            guard.Intrusions[1].Describe());
    }

    /// <summary>
    /// Why: off camera — a sign-in, an arrangement — is cut out of the film, so a window there must
    /// not stop the run. But one still there when the camera comes back is about to be filmed, and
    /// must be caught then.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Off_camera_nothing_counts_until_the_camera_comes_back()
    {
        var guard = Guard(FrameGuardMode.Fail);

        offCamera = true;
        screen.Windows.Add(Foreign(1, "Gone before the camera came back"));
        guard.Check();
        screen.Windows.Clear();
        guard.Check();

        screen.Windows.Add(Teams());
        guard.Check();
        Assert.Null(guard.Fault);

        offCamera = false;
        now = 20_000;
        guard.Check();

        Assert.NotNull(guard.Fault);
        Assert.Equal("Microsoft Teams", guard.Fault.Window);
        Assert.Equal(20_000, guard.Fault.AtMs);
    }

    /// <summary>
    /// Why: "off" means nobody watches — not even a look at the screen, which costs something ten
    /// times a second.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Off_does_not_look_at_all()
    {
        var guard = Guard(FrameGuardMode.Off);

        screen.Windows.Add(Teams());

        Assert.Empty(guard.Check());
        Assert.Equal(0, screen.Looks);
    }

    /// <summary>
    /// Why: a window with no title still has to be named in a way a person recognises — the
    /// program's own description first, its class only as the last resort — and a later take says
    /// which take it was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_window_without_a_title_is_named_by_its_program_and_take()
    {
        var guard = Guard(FrameGuardMode.Warn, take: 1);

        screen.Windows.Add(Foreign(1, string.Empty, "ms-teams.exe") with { Program = "Microsoft Teams" });
        screen.Windows.Add(Foreign(2, string.Empty, "mystery.exe") with { ClassName = "MysteryWnd" });
        guard.Check();

        Assert.Equal(
            ["Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:00 of take 2",
             "Window 'MysteryWnd' (mystery.exe) appeared over the recording at 00:00 of take 2"],
            guard.Intrusions.Select(i => i.Describe()));
    }

    /// <summary>
    /// Why: the setting is read like encoding.slateCheck — "fail" when left out, the three names in any
    /// case, and a typo stops the run rather than switching the guard off unnoticed. The schema must
    /// offer exactly these three, defaulting to "fail".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_setting_reads_fail_warn_and_off_and_nothing_else()
    {
        Assert.Equal(FrameGuardMode.Fail, FrameGuards.Parse(null));
        Assert.Equal(FrameGuardMode.Fail, FrameGuards.Parse(new ProjectConfig().Desktop.FrameGuard));
        Assert.Equal(FrameGuardMode.Warn, FrameGuards.Parse(" WARN "));
        Assert.Equal(FrameGuardMode.Off, FrameGuards.Parse("off"));
        Assert.Contains("\"desktop.frameGuard\"", Assert.Throws<CuelineException>(() => FrameGuards.Parse("stop")).Message);

        var node = ConfigSchema.Nodes()["desktop.frameGuard"];

        Assert.Equal(
            Enum.GetValues<FrameGuardMode>().Select(m => m.ToString().ToLowerInvariant()),
            node.GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("fail", node.GetProperty("default").GetString());
    }

    /// <summary>
    /// Why: in "warn" mode the windows reach the render only through timeline.json, so every take's
    /// intrusions have to be written there with their moments — and a take with none must write
    /// nothing, so every timeline made before the guard existed reads exactly as it did.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_timeline_carries_each_takes_windows_and_nothing_when_there_were_none()
    {
        var timeline = new Timeline([new TimelineStep(1, TimeSpan.FromMilliseconds(5_000), TimeSpan.FromMilliseconds(6_000), TimeSpan.FromMilliseconds(9_000), [])], []);
        var quiet = TimelineFile.ToJson(timeline, [new Take(0, "take-01.mkv", TimeSpan.Zero, TimeSpan.FromMilliseconds(10_000), TimeSpan.FromMilliseconds(3_000))]);
        var seen = TimelineFile.ToJson(timeline, [new Take(0, "take-01.mkv", TimeSpan.Zero, TimeSpan.FromMilliseconds(10_000), TimeSpan.FromMilliseconds(3_000), [Teams(7_500), new Intrusion(TimeSpan.FromMilliseconds(8_000), "New notification", "ShellExperienceHost.exe", Notification: true)])]);

        Assert.DoesNotContain("intrusions", quiet, StringComparison.OrdinalIgnoreCase);

        using var json = JsonDocument.Parse(seen);
        var intrusions = json.RootElement.GetProperty("takes")[0].GetProperty("intrusions");

        Assert.Equal(2, intrusions.GetArrayLength());
        Assert.Equal(7_500, intrusions[0].GetProperty("atMs").GetInt32());
        Assert.Equal("ms-teams.exe", intrusions[0].GetProperty("process").GetString());
        Assert.False(intrusions[0].TryGetProperty("notification", out _));
        Assert.True(intrusions[1].GetProperty("notification").GetBoolean());
    }

    /// <summary>
    /// Why: the render is where somebody is about to watch the film, so in "warn" mode it names every
    /// window with its moment — and says whether it fell in a step (probably in the film) or in a
    /// stretch that is cut out (only in the film if it stayed).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_render_names_every_window_and_whether_it_reached_the_film()
    {
        var timeline = new TimelineDocument("1", [
            new TimelineTakeEntry(
                0,
                "take-01.mkv",
                30_000,
                [new TimelineStepEntry(1, 5_000, 6_000, 9_000), new TimelineStepEntry(2, 9_000, 10_000, 14_000)],
                [new TimelineCutEntry(15_000, 20_000)],
                3_000,
                [new TimelineIntrusionEntry(12_000, "Microsoft Teams", "ms-teams.exe"), new TimelineIntrusionEntry(16_000, "New notification", "ShellExperienceHost.exe", true)]),
        ]);

        var lines = Intrusions.Warnings(timeline, StorySlug.Parse("my-story"), Language.Parse("en"));

        Assert.Equal(2, lines.Count);
        Assert.StartsWith("WARNING: Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:12", lines[0], StringComparison.Ordinal);
        Assert.Contains("during step 2", lines[0], StringComparison.Ordinal);
        Assert.Contains("\"desktop.frameGuard\" is \"warn\"", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("WARNING: A notification ('New notification', ShellExperienceHost.exe)", lines[1], StringComparison.Ordinal);
        Assert.Contains("cut out of the film", lines[1], StringComparison.Ordinal);

        Assert.Empty(Intrusions.Warnings(timeline with { Takes = [timeline.Takes[0] with { Intrusions = null }] }, StorySlug.Parse("my-story"), Language.Parse("en")));
    }

    /// <summary>
    /// Why: the taskbar is always on top, so a picture reaching down to it has it in every frame. It
    /// must be caught like any other window — and named "Taskbar", so the message can say that the
    /// picture is in the wrong place rather than ask somebody to close it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_taskbar_over_the_picture_is_caught_and_named_as_the_taskbar()
    {
        var guard = Guard(FrameGuardMode.Fail);

        screen.Windows.Add(new ScreenWindow(9, 4321, "explorer.exe", "Shell_TrayWnd", string.Empty, new PixelRect(0, 792, 1920, 48)));
        guard.Check();

        Assert.NotNull(guard.Fault);
        Assert.Equal(FrameGuard.Taskbar, guard.Fault.Window);
        Assert.Equal("explorer.exe", guard.Fault.Process);
    }

    /// <summary>
    /// Why: some applications draw their dialogs from a helper they never start themselves — Visual
    /// Studio's progress dialog comes from ServiceHub.ThreadedWaitDialog, started by a broker — so
    /// neither the process, its owner nor its ancestors tie it to the application, and a guard in
    /// "fail" mode stopped a whole Visual Studio take for Visual Studio's own window. A story names
    /// such helpers in DesktopOptions.Companions; only those names are trusted, any other program
    /// still stops the run.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_named_companion_of_the_application_is_not_an_intruder()
    {
        var guard = new FrameGuard(screen, Picture, FrameGuardMode.Fail, new HashSet<int> { App }, Self, () => now, () => offCamera, 0, ["ServiceHub.ThreadedWaitDialog"]);

        screen.Windows.Add(Foreign(7, "Microsoft Visual Studio", "ServiceHub.ThreadedWaitDialog.exe"));
        Assert.Empty(guard.Check());

        screen.Windows.Add(Teams());
        Assert.Single(guard.Check());
        Assert.NotNull(guard.Fault);
    }

    private FrameGuard Guard(FrameGuardMode mode, int take = 0)
        => new(screen, Picture, mode, new HashSet<int> { App }, Self, () => now, () => offCamera, take);

    private static ScreenWindow Foreign(long handle, string title, string process = "other.exe")
        => new(handle, 500 + (int)handle, process, "ForeignWnd", title, new PixelRect(600, 400, 300, 200)) { Ancestors = [10, 4] };

    private static ScreenWindow Teams() => Foreign(42, "Microsoft Teams", "ms-teams.exe");

    private static Intrusion Teams(int at) => new(TimeSpan.FromMilliseconds(at), "Microsoft Teams", "ms-teams.exe");

    private static ScreenWindow Toast()
        => new(77, 900, "ShellExperienceHost.exe", "Windows.UI.Core.CoreWindow", "New notification", new PixelRect(1000, 600, 360, 120));

    /// <summary>A screen made up for the test: whatever windows it is told are above the application.</summary>
    private sealed class FakeScreen : IWindowList
    {
        public List<ScreenWindow> Windows { get; } = [];

        public int Looks { get; private set; }

        public IReadOnlyList<ScreenWindow> AboveTheApplication()
        {
            Looks++;
            return [.. Windows];
        }
    }
}
