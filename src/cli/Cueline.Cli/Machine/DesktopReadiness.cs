namespace Cueline.Cli;

/// <summary>
/// What on this Windows machine can spoil a desktop recording before it starts: notifications that
/// can pop up over it, another program recording the screen, and a display the picture does not fit
/// on.
/// </summary>
/// <param name="DoNotDisturb">
/// Whether Do Not Disturb (Focus Assist on Windows 10) is on, or <c>null</c> when it could not be
/// read. See <see cref="WindowsDesktop.ReadDoNotDisturb"/> for how, and how far that is to be trusted.
/// </param>
/// <param name="NotificationsOff">
/// Whether notifications are switched off altogether (Settings › System › Notifications), or
/// <c>null</c> when the setting is not there.
/// </param>
/// <param name="Recorders">Programs that record the screen, running now — "OBS Studio (obs64.exe)".</param>
/// <param name="Notifiers">Programs known for notifications, running now — "Microsoft Teams (ms-teams.exe)".</param>
/// <param name="GameBarRecording">Whether Xbox Game Bar records in the background, or <c>null</c> when unknown.</param>
/// <param name="Displays">Every display, in physical pixels, with its scaling.</param>
internal sealed record DesktopReadiness(
    bool? DoNotDisturb,
    bool? NotificationsOff,
    IReadOnlyList<string> Recorders,
    IReadOnlyList<string> Notifiers,
    bool? GameBarRecording,
    IReadOnlyList<DisplayInfo> Displays)
{
    /// <summary>Whether asking about Do Not Disturb was refused, as a sandbox does.</summary>
    public bool DoNotDisturbBlocked { get; init; }

    /// <summary>Whether reading the notification switch was refused.</summary>
    public bool NotificationsBlocked { get; init; }

    /// <summary>Whether listing running programs was refused, so <see cref="Recorders"/> and <see cref="Notifiers"/> say nothing.</summary>
    public bool ProgramsBlocked { get; init; }

    /// <summary>Whether reading the Game Bar setting was refused.</summary>
    public bool GameBarBlocked { get; init; }
}
