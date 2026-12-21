namespace Cueline.Artifacts;

/// <summary>One step that played, and its pictures.</summary>
/// <param name="N">Which step this is.</param>
/// <param name="File">
/// The whole screen, relative to the folder this file is in — or absent for a step with no screen of
/// its own to photograph: a clip, an agenda.
/// </param>
/// <param name="Control">The control the step touched, on its own, or absent.</param>
internal sealed record StillEntry(
    int N,
    string? File = null,
    string? Control = null);
