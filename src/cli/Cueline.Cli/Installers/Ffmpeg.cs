namespace Cueline.Cli.Installers;

/// <summary>
/// ffmpeg: what cuts the film together, records a desktop window, and — as ffprobe — measures how
/// long every spoken sentence lasts.
/// <para>
/// Installed with the package manager the machine already has, never downloaded by Cueline itself:
/// a package manager keeps it up to date, puts it on the PATH and takes it away again cleanly. On
/// Linux the package manager needs root, and a tool that quietly runs sudo is not one anybody should
/// trust, so there it only says what to type.
/// </para>
/// </summary>
internal static class Ffmpeg
{
    /// <summary>The winget package: the gyan.dev build, the one ffmpeg.org itself points Windows users to.</summary>
    public const string WingetId = "Gyan.FFmpeg";

    /// <summary>What ffmpeg is for, in one sentence, for every place that has to say it.</summary>
    public const string Purpose =
        "ffmpeg cuts the film together (recording, narration and subtitles into one .mp4) and records " +
        "desktop windows; ffprobe, which comes with it, measures how long each spoken sentence lasts.";

    /// <summary>
    /// Where ffmpeg is, or <c>null</c>. Looks along the PATH first, then — on Windows — where winget
    /// puts it, because a terminal opened before the install still has the old PATH.
    /// </summary>
    public static string? Locate(IMachine machine, string program = FfmpegCommands.Ffmpeg)
    {
        ArgumentNullException.ThrowIfNull(machine);

        if (machine.Which(program) is { } found)
            return found;

        if (machine.Os != HostOs.Windows || machine.Environment("LOCALAPPDATA") is not { } local)
            return null;

        return machine
            .Find(Path.Combine(local, "Microsoft", "WinGet", "Packages"), $"{program}.exe")
            .Where(p => p.Contains(WingetId + "_", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .LastOrDefault();
    }

    /// <summary>How ffmpeg would be installed on this machine.</summary>
    public static InstallPlan Plan(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return machine.Os switch
        {
            HostOs.Windows when machine.Which("winget") is not null => new(
                "winget",
                ["install", "--id", WingetId, "--exact", "--source", "winget",
                 "--accept-package-agreements", "--accept-source-agreements"],
                @"%LOCALAPPDATA%\Microsoft\WinGet\Packages\Gyan.FFmpeg_...\ffmpeg-...\bin, which winget adds to your PATH"),

            HostOs.Windows => new(
                null, [],
                "wherever you unpack it",
                "winget is not on this machine. Install \"App Installer\" from the Microsoft Store and run " +
                "this again, or download a build from https://www.gyan.dev/ffmpeg/builds/, unpack it and " +
                "add its bin folder to your PATH."),

            HostOs.MacOS when machine.Which("brew") is not null => new(
                "brew",
                ["install", "ffmpeg"],
                "/opt/homebrew/bin on Apple silicon, /usr/local/bin on Intel — both already on your PATH"),

            HostOs.MacOS => new(
                null, [],
                "/opt/homebrew/bin",
                "Homebrew is not on this machine. Install it from https://brew.sh, then: brew install ffmpeg"),

            _ => new(
                null, [],
                "/usr/bin",
                "Install it with your distribution's package manager, which needs root:\n" +
                "  sudo apt-get install ffmpeg      (Debian, Ubuntu)\n" +
                "  sudo dnf install ffmpeg          (Fedora)\n" +
                "  sudo pacman -S ffmpeg            (Arch)"),
        };
    }

    /// <summary>
    /// Installs ffmpeg unless it is already there, saying what it does and where ffmpeg ends up.
    /// <paramref name="dryRun"/> says all of that and runs nothing.
    /// </summary>
    public static async Task<int> InstallAsync(IMachine machine, TextWriter output, bool dryRun = false)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(output);

        output.WriteLine(Purpose);
        output.WriteLine();

        if (Locate(machine) is { } existing)
        {
            output.WriteLine($"ffmpeg is already installed: {existing}");

            // winget sets the PATH for terminals opened afterwards, not for this one. Installing again
            // would not change that; a new terminal does.
            output.WriteLine(machine.Which(FfmpegCommands.Ffmpeg) is null
                ? "It is not on this terminal's PATH yet: open a new terminal, so it gets the PATH the installer set, and run cueline doctor again."
                : "Nothing to do.");

            return 0;
        }

        var plan = Plan(machine);

        if (plan.Program is null)
        {
            output.WriteLine("ffmpeg is not installed, and there is nothing Cueline can run to install it here.");
            output.WriteLine(plan.Manual);

            return 1;
        }

        output.WriteLine($"ffmpeg is not installed. Installing it with {(plan.Program == "winget" ? "winget, Windows' own package manager" : "Homebrew")}:");
        output.WriteLine($"  {plan.CommandLine}");
        output.WriteLine($"It lands in {plan.Lands}.");

        if (dryRun)
        {
            output.WriteLine();
            output.WriteLine("--dry-run: nothing was run.");

            return 0;
        }

        output.WriteLine();

        var exit = await machine.RunAsync(plan.Program, plan.Arguments);

        output.WriteLine();

        if (exit != 0)
        {
            output.WriteLine($"{plan.Program} stopped with exit code {exit}; ffmpeg was not installed. Run the command above yourself to see why.");

            return exit;
        }

        var landed = Locate(machine);

        output.WriteLine(landed is null
            ? "Installed. Open a new terminal so the PATH picks it up, then check with: cueline doctor"
            : $"Installed: {landed}\nOpen a new terminal so the PATH picks it up, then check with: cueline doctor");

        return 0;
    }
}
