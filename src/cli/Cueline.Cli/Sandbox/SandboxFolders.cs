using Cueline.Artifacts;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// The folders inside the Sandbox, the same on every machine.
/// <para>
/// Written out as Windows paths, not built with <see cref="Path"/>: they name places on a Windows
/// that is not this machine, and the tests that check them run on Linux too.
/// </para>
/// </summary>
internal static class SandboxFolders
{
    /// <summary>Everything of Cueline's inside the Sandbox lives under this folder.</summary>
    public const string Root = @"C:\Cueline";

    /// <summary>
    /// The cache as the story inside sees it: a folder of the Sandbox's own, into which only the story's
    /// working folder and the staging folder are shared — never the rest of the project's cache.
    /// </summary>
    public const string Cache = Root + @"\cache";

    /// <summary>The work folder inside the Sandbox's cache; the story's own folder below it is shared with write access.</summary>
    public const string Work = Cache + @"\" + ProjectPaths.WorkFolderName;

    /// <summary>The staging folder inside the cache: the bootstrap script, the installers, the signals back.</summary>
    public const string Staging = Cache + @"\" + SandboxStaging.FolderName;

    /// <summary>The test project's build output, shared read-only.</summary>
    public const string TestsIn = Root + @"\in\tests";

    /// <summary>The project's assets, shared read-only.</summary>
    public const string AssetsIn = Root + @"\in\assets";

    /// <summary>The project's scripts, shared read-only.</summary>
    public const string ScriptsIn = Root + @"\in\scripts";

    /// <summary>
    /// The project as the story sees it inside the Sandbox: a folder of the Sandbox's own, holding the
    /// Sandbox's <c>cueline.json</c> and a copy of the build output the tests may write beside.
    /// </summary>
    public const string Project = Root + @"\project";

    /// <summary>The copy of the build output the story is played from.</summary>
    public const string Tests = Project + @"\tests";

    /// <summary>Where finished films would go inside the Sandbox. Shared with nothing: films are cut on the host.</summary>
    public const string Films = Root + @"\films";

    /// <summary>This machine's .NET, shared read-only.</summary>
    public const string Dotnet = Root + @"\tools\dotnet";

    /// <summary>This machine's ffmpeg folder, shared read-only.</summary>
    public const string Ffmpeg = Root + @"\tools\ffmpeg";

    /// <summary>This machine's Playwright browsers, shared read-only.</summary>
    public const string Browsers = Root + @"\tools\ms-playwright";

    /// <summary>The fonts of <c>"requires.fonts"</c>, copied into the staging folder and installed from there.</summary>
    public const string Fonts = Staging + @"\" + SandboxStaging.Fonts;

    /// <summary>A file inside a Sandbox folder.</summary>
    public static string In(string folder, string name) => folder + @"\" + name;
}
