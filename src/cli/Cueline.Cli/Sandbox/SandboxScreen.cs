namespace Cueline.Cli.Sandbox;

/// <summary>The size of the Sandbox desktop, as much of it as the taskbar leaves free.</summary>
/// <param name="Width">Width, in physical pixels.</param>
/// <param name="Height">Height, in physical pixels.</param>
internal sealed record SandboxScreen(int Width, int Height);
