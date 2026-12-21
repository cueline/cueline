namespace Cueline.Artifacts;

/// <summary>
/// How an isolated recording runs inside Windows Sandbox: <c>"sandbox": { "memoryInMB": 4096 }</c>.
/// <para>
/// Only read when the recording is isolated (<c>"isolation": "sandbox"</c> or
/// <c>cueline render --isolated</c>). The Sandbox's clipboard, printers, microphone and camera are
/// always switched off: none of them has anything to do with a recording, and each is a way for the
/// person's own work to reach the frame.
/// </para>
/// </summary>
internal sealed record SandboxEntry
{
    /// <summary>The value of <c>"isolation"</c> that records on this desktop.</summary>
    public const string IsolationNone = "none";

    /// <summary>The value of <c>"isolation"</c> that records inside Windows Sandbox.</summary>
    public const string IsolationSandbox = "sandbox";

    /// <summary>
    /// How much memory the Sandbox gets, in megabytes. Windows raises anything below what it needs to
    /// boot (2048) to that.
    /// </summary>
    public int MemoryInMB { get; init; } = 4096;

    /// <summary>
    /// Whether the Sandbox has a network. On by default, because a web story has to reach its site;
    /// switch it off for a desktop application that needs none.
    /// </summary>
    public bool Networking { get; init; } = true;

    /// <summary>Whether the Sandbox shares the graphics card; off, it draws in software (WARP).</summary>
    public bool VGpu { get; init; } = true;

    /// <summary>How long the recording inside the Sandbox may take, in minutes, before Cueline gives up on it.</summary>
    public int TimeoutMinutes { get; init; } = 30;

    /// <summary>
    /// Installers run inside the Sandbox, in order, before the story plays — the application a
    /// desktop story records, or anything it needs. The Sandbox is a clean Windows every time.
    /// </summary>
    public SandboxInstallerEntry[] Installers { get; init; } = [];

    /// <summary>
    /// Folders of this machine shared with the Sandbox, besides Cueline's own: test data, an
    /// application's build used without an installer. Each appears at the same path inside unless it
    /// says otherwise, so absolute paths in the tests keep working. One list for the whole project.
    /// </summary>
    public SandboxFolderEntry[] Folders { get; init; } = [];

    /// <summary>
    /// Environment variables set for the whole machine inside the Sandbox, before the installers run
    /// and the story plays. One set for the whole project.
    /// </summary>
    public Dictionary<string, string> Env { get; init; } = [];

    /// <summary>
    /// A PowerShell <c>.ps1</c> run inside the Sandbox between two films of a queue
    /// (<c>cueline render --isolated</c> with several films, which records them all in one Sandbox) —
    /// to close what a story's own teardown leaves open. Relative to the project or absolute;
    /// <c>{assets}</c> and the other folders may be named. One for the whole project; a script that
    /// fails is a warning, and the next film plays.
    /// </summary>
    public string? BetweenStories { get; init; }
}
