namespace Cueline.Artifacts;

/// <summary>A window that came up over a desktop recording, measured from the take's own start.</summary>
/// <param name="AtMs">When it appeared.</param>
/// <param name="Window">What it is called.</param>
/// <param name="Process">The program it belongs to — <c>ms-teams.exe</c>.</param>
/// <param name="Notification"><c>true</c> for a Windows notification, absent for a program's own window.</param>
internal sealed record TimelineIntrusionEntry(int AtMs, string Window, string Process, bool? Notification = null);
