namespace Cueline.Render;

/// <summary>
/// How to run one speech engine.
/// <para>
/// <b>The text is never an argument.</b> It goes in over standard input, because narration is prose
/// with apostrophes, quotes and letters outside ASCII, and a command line mangles all three
/// differently on every platform. There is no token for it, so nobody can configure the mistake.
/// </para>
/// </summary>
/// <param name="Command">The program to run.</param>
/// <param name="Args">Its arguments. <c>{voice}</c> and <c>{out}</c> are replaced.</param>
/// <param name="Extension">What it writes, without the dot.</param>
internal sealed record EngineConfig(string Command, IReadOnlyList<string> Args, string Extension)
{
    /// <summary>
    /// The folder the program is started in — the project, when the engine comes from
    /// <c>cueline.json</c> — so a script or a model named by a relative path is found relative to the
    /// project and not to wherever the command was typed. <c>null</c> starts it where Cueline runs.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Whether this is Piper started by its bare name — the built-in engine, or a project's own
    /// <c>"piper"</c> entry whose command is still just <c>piper</c>. Such an engine runs the Piper
    /// <c>cueline install piper</c> put down, and reads a voice named like <c>en_US-ljspeech-high</c>
    /// from the voices it downloaded, when they are there. See <see cref="Speech.PiperTool"/>.
    /// </summary>
    public bool FindsInstalledPiper { get; init; }
}
