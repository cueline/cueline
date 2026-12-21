using Cueline.Artifacts;

namespace Cueline.Cli.Sandbox;

/// <summary>Everything about this machine and project a run in the Sandbox is planned from.</summary>
/// <param name="Paths">The project's folders on this machine.</param>
/// <param name="ConfigText">The project's <c>cueline.json</c> as written, or <c>null</c> when it has none.</param>
/// <param name="AssemblyPath">The built test assembly.</param>
/// <param name="Slug">The story, whose working folder the recording lands in.</param>
/// <param name="Plays">What to play, in order.</param>
/// <param name="Tools">What this machine lends.</param>
/// <param name="Installers">What to install first.</param>
/// <param name="Settings">The project's <c>"sandbox"</c> settings.</param>
/// <param name="Screen">The size the Sandbox's desktop must have before playing, or <c>null</c> when any will do.</param>
/// <param name="ViaLogon">Whether the bootstrap starts as the logon command (no <c>wsb</c>) rather than through <c>wsb exec</c>.</param>
/// <param name="Shared">The project's own folders, <c>"sandbox.folders"</c>, already checked: see <see cref="SandboxPlan.SharedFolders"/>.</param>
/// <param name="Fonts">The font files of <c>"requires.fonts"</c> to install inside.</param>
/// <param name="Stories">
/// A queue recorded in this one Sandbox (<c>cueline render --isolated</c> with several films), each
/// story with its own plays and its own result; <c>null</c> for one story — <paramref name="Slug"/>
/// and <paramref name="Plays"/> — as before. See <see cref="SandboxBootstrap"/>.
/// </param>
/// <param name="BetweenStories">A <c>.ps1</c> on this machine run inside between two films of a queue (<c>"sandbox.betweenStories"</c>), or <c>null</c>.</param>
/// <param name="StopOnError">In a queue: once a film fails, play none of the rest (<c>--stop-on-error</c>).</param>
internal sealed record SandboxRequest(
    ProjectPaths Paths,
    string? ConfigText,
    string AssemblyPath,
    string Slug,
    IReadOnlyList<SandboxPlay> Plays,
    SandboxTools Tools,
    IReadOnlyList<SandboxInstaller> Installers,
    SandboxEntry Settings,
    (int Width, int Height)? Screen,
    bool ViaLogon,
    IReadOnlyList<MappedFolder>? Shared = null,
    IReadOnlyList<SandboxFont>? Fonts = null,
    IReadOnlyList<SandboxStory>? Stories = null,
    string? BetweenStories = null,
    bool StopOnError = false)
{
    /// <summary>Whether this Sandbox records a queue of stories rather than one.</summary>
    public bool IsQueue => Stories is { Count: > 0 };

    /// <summary>The stories whose working folders the Sandbox writes to: the queue's, or the one story's.</summary>
    public IReadOnlyList<string> Slugs => IsQueue ? [.. Stories!.Select(s => s.Slug)] : [Slug];
}
