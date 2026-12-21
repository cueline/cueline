namespace Cueline.Cli.Sandbox;

/// <summary>The tools this machine lends the Sandbox, read-only, each <c>null</c> when it is not lent.</summary>
/// <param name="Dotnet">The .NET installation folder, the one <c>dotnet.exe</c> is in.</param>
/// <param name="Ffmpeg">The folder <c>ffmpeg.exe</c> is in.</param>
/// <param name="Browsers">Playwright's browser folder.</param>
internal sealed record SandboxTools(string? Dotnet, string? Ffmpeg, string? Browsers);
