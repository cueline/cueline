namespace Cueline.Cli;

/// <summary>One font file of this machine, found for a family of <c>"requires.fonts"</c>.</summary>
/// <param name="Family">The family it was found for, as <c>"requires.fonts"</c> writes it.</param>
/// <param name="Path">The file.</param>
/// <param name="Name">The name the Windows font registry gives it: <c>Inter Bold (TrueType)</c>.</param>
internal sealed record FontFile(string Family, string Path, string Name);
