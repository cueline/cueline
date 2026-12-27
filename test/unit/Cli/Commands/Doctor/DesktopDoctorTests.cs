using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>What <c>cueline doctor</c> says before a desktop recording, from what a machine reported.</summary>
public sealed class DesktopDoctorTests
{
    /// <summary>
    /// Why: before a desktop recording doctor has to say what can spoil it — Do Not Disturb, programs
    /// that pop up messages, another screen recorder, a picture that does not fit on the display — as
    /// warnings, never as things to fix, and "unknown" rather than a guess when Windows does not say.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_says_what_can_spoil_a_desktop_recording_and_admits_what_it_cannot_tell()
    {
        var display = new DisplayInfo(0, 0, 1920, 1080, 150, Primary: true);
        var worried = Doctor.BeforeDesktopRecording(
            new DesktopReadiness(false, false, ["OBS Studio (obs64.exe)"], ["Microsoft Teams (ms-teams.exe)"], true, [display]),
            1920,
            1080);
        var calm = Doctor.BeforeDesktopRecording(
            new DesktopReadiness(true, null, [], ["Microsoft Teams (ms-teams.exe)"], false, [display]),
            1280,
            720);
        var unknown = Doctor.BeforeDesktopRecording(new DesktopReadiness(null, null, [], [], null, []), 1280, 720);

        Assert.Contains(worried, l => l.StartsWith("do not disturb", StringComparison.Ordinal) && l.Contains("WARNING — off", StringComparison.Ordinal));
        Assert.Contains(worried, l => l.StartsWith("notifiers", StringComparison.Ordinal) && l.Contains("WARNING", StringComparison.Ordinal) && l.Contains("ms-teams.exe", StringComparison.Ordinal));
        Assert.Contains(worried, l => l.StartsWith("recorders", StringComparison.Ordinal) && l.Contains("obs64.exe", StringComparison.Ordinal));
        Assert.Contains(worried, l => l.StartsWith("game bar", StringComparison.Ordinal));
        Assert.Contains(worried, l => l.StartsWith("display", StringComparison.Ordinal) && l.Contains("1920x1080 at 150 % (primary)", StringComparison.Ordinal));
        Assert.Contains(worried, l => l.StartsWith("picture", StringComparison.Ordinal) && l.Contains("WARNING", StringComparison.Ordinal));

        Assert.DoesNotContain(calm, l => l.Contains("WARNING", StringComparison.Ordinal));
        Assert.Contains(calm, l => l.StartsWith("picture", StringComparison.Ordinal) && l.Contains("fits", StringComparison.Ordinal));

        Assert.Contains(unknown, l => l.StartsWith("do not disturb   unknown", StringComparison.Ordinal));
        Assert.Equal(
            ["desktop          not checked — recording a desktop application needs Windows"],
            Doctor.BeforeDesktopRecording(null, 1280, 720));
    }

    /// <summary>
    /// Why: the taskbar is always on top, so a picture that reaches it has the taskbar in it and the
    /// frame guard stops the take. Doctor has to measure the picture against the part of the display
    /// the taskbar leaves free, not the whole display, or it says "fits" before a take that fails.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_picture_has_to_fit_above_the_taskbar()
    {
        var display = new DisplayInfo(0, 0, 1920, 1080, 100, Primary: true, WorkWidth: 1920, WorkHeight: 1032);
        var lines = Doctor.BeforeDesktopRecording(new DesktopReadiness(true, null, [], [], null, [display]), 1280, 980);

        Assert.Contains(lines, l => l.StartsWith("picture", StringComparison.Ordinal) && l.Contains("WARNING", StringComparison.Ordinal) && l.Contains("1920x1032", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: each refused read is said as unknown on its own line, never as the calm answer: a list of
    /// programs that could not be read is not "no other screen recorder running".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(true, false, false, false, "do not disturb ")]
    [InlineData(false, true, false, false, "notifications ")]
    [InlineData(false, false, true, false, "recorders ")]
    [InlineData(false, false, false, true, "game bar ")]
    public void A_refused_read_is_warned_of_on_its_own_line(bool doNotDisturb, bool notifications, bool programs, bool gameBar, string check)
    {
        var readiness = new DesktopReadiness(doNotDisturb ? null : true, null, [], [], null, [])
        {
            DoNotDisturbBlocked = doNotDisturb,
            NotificationsBlocked = notifications,
            ProgramsBlocked = programs,
            GameBarBlocked = gameBar,
        };

        var lines = Doctor.BeforeDesktopRecording(readiness, 1280, 720);

        var warned = Assert.Single(lines, l => l.Contains("WARNING — unknown", StringComparison.Ordinal));
        Assert.StartsWith(check, warned, StringComparison.Ordinal);
        Assert.Equal(!programs, lines.Any(l => l.Contains("no other screen recorder running", StringComparison.Ordinal)));
    }
}
