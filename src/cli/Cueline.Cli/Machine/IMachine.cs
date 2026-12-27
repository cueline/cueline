using System.Runtime.InteropServices;

using Cueline.Cli.Installers;
using Cueline.Render.Speech;

namespace Cueline.Cli;

/// <summary>
/// The parts of the machine an installer looks at and changes: the operating system, the PATH, the
/// environment, and starting programs.
/// <para>
/// Behind an interface so that what an installer <i>would</i> do can be tested on any machine without
/// installing anything. A test that really ran winget would install ffmpeg on whoever ran it.
/// </para>
/// </summary>
internal interface IMachine
{
    /// <summary>The operating system.</summary>
    HostOs Os { get; }

    /// <summary>Which processor the machine has, for picking Playwright's own Node.js build.</summary>
    Architecture Architecture { get; }

    /// <summary>An environment variable, or <c>null</c>.</summary>
    string? Environment(string name);

    /// <summary>The full path of a program found on the PATH, or <c>null</c> when it is not there.</summary>
    string? Which(string program);

    /// <summary>
    /// Whether a program starts at all — asked of the program itself rather than looked up along the
    /// PATH, which would miss the shims, aliases and wrappers people actually install things as.
    /// </summary>
    Task<bool> StartsAsync(string program);

    /// <summary>Whether a folder exists.</summary>
    bool FolderExists(string path);

    /// <summary>The files under <paramref name="folder"/> matching <paramref name="pattern"/>, at any depth.</summary>
    IEnumerable<string> Find(string folder, string pattern);

    /// <summary>
    /// Runs a program with the console handed straight to it, so a person sees its progress as it
    /// happens, and returns its exit code.
    /// </summary>
    Task<int> RunAsync(string program, IReadOnlyList<string> arguments);

    /// <summary>
    /// What can spoil a desktop recording on this machine, or <c>null</c> where there is no Windows
    /// desktop to record. Nothing, unless a machine says otherwise.
    /// </summary>
    DesktopReadiness? Desktop() => null;

    /// <summary>
    /// The languages Windows' OCR reads on this machine, for <c>cueline scan</c> — or <c>null</c>
    /// where it cannot be asked. Nothing can be asked, unless a machine says otherwise.
    /// </summary>
    IReadOnlyList<string>? OcrLanguages() => null;

    /// <summary>
    /// The voices installed in Windows, for the <c>windows</c> speech engine — or <c>null</c> where they
    /// cannot be asked. Nothing can be asked, unless a machine says otherwise.
    /// </summary>
    Task<IReadOnlyList<VoiceInfo>?> WindowsVoicesAsync() => Task.FromResult<IReadOnlyList<VoiceInfo>?>(null);

    /// <summary>
    /// Why Cueline Voice cannot be used now, or <c>null</c> when it is running. Nothing is asked, unless
    /// a machine says otherwise.
    /// </summary>
    Task<string?> CuelineVoiceProblemAsync() => Task.FromResult<string?>(null);

    /// <summary>
    /// The memory, disk and graphics card Cueline Voice would use, or <c>null</c> where they cannot be
    /// asked. Nothing is asked, unless a machine says otherwise. See <see cref="VoiceAdvisor"/>.
    /// </summary>
    Task<VoiceHardware?> VoiceHardwareAsync() => Task.FromResult<VoiceHardware?>(null);

    /// <summary>
    /// What this machine has for recording in Windows Sandbox, or <c>null</c> where there is no
    /// Windows to ask. Nothing, unless a machine says otherwise.
    /// </summary>
    Task<Sandbox.SandboxReadiness?> SandboxAsync() => Task.FromResult<Sandbox.SandboxReadiness?>(null);

    /// <summary>
    /// The fonts installed on this machine, by family or face name — or <c>null</c> where they cannot
    /// be asked. Nothing can be asked, unless a machine says otherwise. See <see cref="InstalledFonts"/>.
    /// </summary>
    IReadOnlyList<string>? Fonts() => null;

    /// <summary>
    /// Whether reading the installed fonts was refused (a sandbox), which is why <see cref="Fonts"/> and
    /// <see cref="FontFiles"/> are <c>null</c>. Not refused, unless a machine says otherwise.
    /// </summary>
    bool FontsBlocked() => false;

    /// <summary>
    /// The font files that hold <paramref name="families"/> on this machine — to install them inside
    /// Windows Sandbox — or <c>null</c> where they cannot be asked. Nothing can be asked, unless a
    /// machine says otherwise. See <see cref="InstalledFonts.FilesFor"/>.
    /// </summary>
    IReadOnlyList<FontFile>? FontFiles(IReadOnlyList<string> families) => null;

    /// <summary>
    /// Starts the project's browser and closes it: <c>null</c> when it started, otherwise why not. Nothing
    /// is started, unless a machine says otherwise. See <see cref="BrowserStart"/>.
    /// </summary>
    Task<string?> StartBrowserAsync(BrowserEngine engine, string folder) => Task.FromResult<string?>(null);
}
