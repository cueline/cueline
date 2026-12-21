namespace Cueline.Desktop;

/// <summary>
/// The frame guard stopped the recording: a window that is not the application's came up over it. The
/// run has already said why, so no failure report is written for it.
/// </summary>
/// <param name="message">Why the guard stopped the run.</param>
internal sealed class FrameGuardStoppedException(string message) : CuelineException(message);
