using System.Runtime.InteropServices;

namespace Cueline.Render.Speech;

/// <summary>
/// Where <c>cueline install piper</c> puts Piper and its voices, and how the built-in <c>piper</c>
/// engine finds them there — so that nobody edits a PATH or writes a full path into
/// <c>cueline.json</c> to use what Cueline itself installed.
/// <para>
/// One folder per user, shared by every project, like Playwright's browsers: a voice is sixty
/// megabytes, and downloading it again for each project would be a waste nobody asked for.
/// </para>
/// <list type="bullet">
/// <item>Windows: <c>%LOCALAPPDATA%\cueline\piper</c></item>
/// <item>macOS: <c>~/Library/Application Support/cueline/piper</c></item>
/// <item>Linux: <c>$XDG_DATA_HOME/cueline/piper</c>, or <c>~/.local/share/cueline/piper</c></item>
/// <item>anywhere: <c>CUELINE_PIPER_HOME</c>, when it is set</item>
/// </list>
/// </summary>
internal static class PiperTool
{
    /// <summary>The Piper release Cueline installs: the last one with ready-built programs.</summary>
    public const string Release = "2023.11.14-2";

    /// <summary>The environment variable that moves the folder somewhere else.</summary>
    public const string HomeVariable = "CUELINE_PIPER_HOME";

    /// <summary>
    /// The file written last by an install. A folder without it is a download or an unpacking that
    /// was interrupted, and a program that may not start.
    /// </summary>
    public const string CompleteMarker = "INSTALLATION_COMPLETE";

    /// <summary>
    /// The folder, or <c>null</c> when the environment does not say where the user's folders are.
    /// </summary>
    /// <param name="environment">Reads an environment variable; <c>null</c> when it is not set.</param>
    /// <param name="os">The operating system.</param>
    public static string? Home(Func<string, string?> environment, OSPlatform os)
    {
        ArgumentNullException.ThrowIfNull(environment);

        if (environment(HomeVariable) is { Length: > 0 } set)
            return Path.GetFullPath(set);

        if (os == OSPlatform.Windows)
            return environment("LOCALAPPDATA") is { Length: > 0 } local ? Path.Combine(local, "cueline", "piper") : null;

        var home = environment("HOME");

        if (os == OSPlatform.OSX)
            return home is { Length: > 0 } ? Path.Combine(home, "Library", "Application Support", "cueline", "piper") : null;

        if (environment("XDG_DATA_HOME") is { Length: > 0 } data)
            return Path.Combine(data, "cueline", "piper");

        return home is { Length: > 0 } ? Path.Combine(home, ".local", "share", "cueline", "piper") : null;
    }

    /// <summary>The folder on this machine, read from the real environment.</summary>
    public static string? Home() => Home(Environment.GetEnvironmentVariable, ThisOs);

    /// <summary>Where the release is unpacked: its archive holds one folder, <c>piper</c>.</summary>
    public static string ReleaseFolder(string home) => Path.Combine(home, Release);

    /// <summary>The program, where an install puts it.</summary>
    public static string Executable(string home, OSPlatform os) => ProgramIn(ReleaseFolder(home), os);

    /// <summary>Where the program is in a folder the release archive was unpacked into.</summary>
    public static string ProgramIn(string unpacked, OSPlatform os)
        => Path.Combine(unpacked, "piper", os == OSPlatform.Windows ? "piper.exe" : "piper");

    /// <summary>Where the voices are kept: <c>&lt;name&gt;.onnx</c> with its <c>&lt;name&gt;.onnx.json</c> beside it.</summary>
    public static string VoicesFolder(string home) => Path.Combine(home, "voices");

    /// <summary>
    /// The program Cueline installed, or <c>null</c> when there is none, or only the beginning of one.
    /// </summary>
    public static string? Installed(string? home, OSPlatform os)
    {
        if (home is null)
            return null;

        var program = Executable(home, os);

        return File.Exists(program) && File.Exists(Path.Combine(ReleaseFolder(home), CompleteMarker)) ? program : null;
    }

    /// <summary>
    /// Whether a voice is written as a name — <c>en_US-ljspeech-high</c> — rather than as a file. Only a
    /// name is ever looked up among the installed voices; a path is the project's own and used as it is.
    /// </summary>
    public static bool IsName(string voice)
        => !string.IsNullOrWhiteSpace(voice)
            && voice.IndexOfAny(['/', '\\', ':']) < 0
            && !voice.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase)
            && !voice.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The model of an installed voice, or <c>null</c> when it is not installed: both the
    /// <c>.onnx</c> and the <c>.onnx.json</c> Piper reads beside it have to be there.
    /// </summary>
    public static string? Model(string? home, string voice)
    {
        if (home is null || !IsName(voice))
            return null;

        var model = Path.Combine(VoicesFolder(home), voice + ".onnx");

        return File.Exists(model) && File.Exists(model + ".json") ? model : null;
    }

    /// <summary>
    /// Whether the project keeps the voice itself, as <c>&lt;name&gt;.onnx</c> in the folder Piper is
    /// started in — which is how a voice fetched with Piper's own Python downloader is found.
    /// </summary>
    public static bool InProject(string? projectRoot, string voice)
        => projectRoot is not null && IsName(voice) && File.Exists(Path.Combine(projectRoot, voice + ".onnx"));

    /// <summary>
    /// What the engine actually runs for a sentence: the installed program instead of the bare word
    /// <c>piper</c>, and the installed model instead of a voice's name — each only when it is there.
    /// A project that keeps the voice in its own folder keeps it; nothing else changes.
    /// </summary>
    public static (string Command, string Voice) Resolve(string command, string voice, string? projectRoot, string? home)
    {
        var program = Installed(home, ThisOs) ?? command;
        var model = InProject(projectRoot, voice) ? null : Model(home, voice);

        return (program, model ?? voice);
    }

    /// <summary>This operating system, as <see cref="OSPlatform"/>.</summary>
    public static OSPlatform ThisOs
        => OperatingSystem.IsWindows() ? OSPlatform.Windows
            : OperatingSystem.IsMacOS() ? OSPlatform.OSX
            : OSPlatform.Linux;
}
