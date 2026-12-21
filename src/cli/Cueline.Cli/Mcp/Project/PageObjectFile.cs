namespace Cueline.Cli.Mcp;

/// <summary>A page object the server found.</summary>
/// <param name="Name">The class.</param>
/// <param name="Path">The file it is declared in.</param>
/// <param name="Style">
/// How it reaches the camera: <c>inheritance</c> (<c>: PlaywrightPageObject</c>, <c>: SeleniumPageObject</c> or
/// <c>: DesktopObject</c>),
/// <c>composition</c> (handed an <c>ICamera</c>), or <c>page</c> (in a Pages folder, and neither).
/// </param>
internal sealed record PageObjectFile(string Name, string Path, string Style);
