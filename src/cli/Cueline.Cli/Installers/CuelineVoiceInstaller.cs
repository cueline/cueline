using System.IO.Compression;
using System.Text;

using Cueline.Artifacts;
using Cueline.Render.Speech;

namespace Cueline.Cli.Installers;

/// <summary>One model file the program's installer downloads: its path under the data folder and its size.</summary>
internal sealed record CuelineVoiceModelFile(string Path, long Size);

/// <summary>
/// The release of Cueline Voice that is downloaded, what its archive must be, and the model files its installer
/// puts in the data folder last (none listed: nothing to check).
/// </summary>
internal sealed record CuelineVoiceRelease(
    string Version, string Url, long Size, string Sha256, IReadOnlyList<CuelineVoiceModelFile>? Models = null)
{
    /// <summary>The release this Cueline installs.</summary>
    public static CuelineVoiceRelease Pinned { get; } = new(
        "0.1.0",
        "https://github.com/cueline/cueline-voice/releases/download/v0.1.0/cueline-voice-0.1.0.zip",
        13_452_725,
        "6ea746c5be82a053bbf957d6a036935be30ae9ecf370c7a96b9622d50ff371df",
        PinnedModels());

    // The release's cueline_voice/models.py: each model sits under models\<id>\<commit>, and its complete()
    // compares the file sizes the same way. Check it whenever the pin moves.
    private static CuelineVoiceModelFile[] PinnedModels()
    {
        const string voxcpm2 = "models/voxcpm2/7936080b41163874f38610f46f438e2c0757f9fd/";
        const string audioseal = "models/audioseal/3c19eba53390776cf2cc9ed5f6c9ac67ce72ecba/";

        return
        [
            new(voxcpm2 + "model.safetensors", 4_580_080_592),
            new(voxcpm2 + "audiovae.pth", 376_951_122),
            new(voxcpm2 + "config.json", 4_336),
            new(voxcpm2 + "tokenizer.json", 3_676_772),
            new(voxcpm2 + "tokenizer_config.json", 5_059),
            new(voxcpm2 + "special_tokens_map.json", 1_632),
            new(audioseal + "generator_base.pth", 58_805_980),
            new(audioseal + "detector_base.pth", 34_667_641),
        ];
    }
}

/// <summary>
/// <c>cueline install cueline-voice</c>: downloads the program, checks it against the pinned SHA-256, runs its
/// own installer and starts it. Each download is agreed to first, at the question or with <c>--yes</c>.
/// </summary>
internal sealed class CuelineVoiceInstaller(
    IMachine machine, TextWriter output, ICuelineVoiceProcesses processes, HttpClient? http = null,
    CuelineVoiceRelease? release = null, Func<TimeSpan, Task>? delay = null)
{
    private const string Program = "cueline-voice.exe";

    // What the program's installer prints: its verdict, and the question the piped line has already answered.
    private const string Suitable = "YES - this computer";
    private const string Unsuitable = "NO - this computer";
    private const string Question = "Continue? [y/N]";

    // The installer's exit code for "not suitable" and for "you said no".
    private const int Declined = 4;

    // The bootstrap's exit code for a failure that running it once more resumes.
    private const int Retry = 1;

    private static readonly TimeSpan StartLimit = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan StartWait = TimeSpan.FromSeconds(2);

    // What the pinned release's own installer downloads, from where and under which licences, as its
    // bootstrap.ps1 and setup.py say it before each download. Said here before the first download too, so
    // that --yes, which answers both questions in advance, is an answer to something the person has read.
    // Check it against the release's THIRD-PARTY-NOTICES.md whenever the pin moves.
    private static readonly string[] LaterDownloads =
    [
        "  then       its installer downloads about 90 MB and checks this computer:",
        "               github.com            uv, the installer of Python packages (Apache-2.0 or MIT)",
        "               releases.astral.sh    Python 3.12 (PSF License), from github.com if that site does not answer",
        "             then about 7 GB, and the program is started:",
        "               download.pytorch.org  PyTorch (BSD-3-Clause and others), with NVIDIA libraries under",
        "                                     https://docs.nvidia.com/cuda/eula/index.html",
        "                                     https://docs.nvidia.com/cudnn/reference/eula",
        "               pypi.org              Python packages (open-source licences, some LGPL and MPL)",
        "               huggingface.co        VoxCPM2 speech model (Apache-2.0), AudioSeal watermark (MIT)",
        "             these sites see your IP address",
    ];

    private readonly CuelineVoiceRelease _release = release ?? CuelineVoiceRelease.Pinned;

    private string Notices => $"https://github.com/cueline/cueline-voice/blob/v{_release.Version}/THIRD-PARTY-NOTICES.md";

    /// <summary>
    /// Installs and starts the program, or only starts it when it is installed. <paramref name="yes"/> agrees to
    /// everything in advance; otherwise it asks at <paramref name="asking"/>, and stops when nobody is there.
    /// </summary>
    public async Task<int> InstallAsync(bool dryRun, bool yes, Terminal? asking)
    {
        if (machine.Os != HostOs.Windows)
        {
            output.WriteLine("Cueline Voice is for Windows only; nothing was installed.");

            return 1;
        }

        var data = DataFolder();
        var program = Path.Combine(data, Program);
        var mayAsk = !yes && asking is { Interactive: true };

        // cueline-voice.exe is written before the large download, even when it is declined;
        // runtime\packages once the packages are all there, but before the models are downloaded.
        if (Installed(data, program))
        {
            if (await RunningAsync(program))
            {
                output.WriteLine($"Cueline Voice is installed and running. {HowToStop(program)}");

                return 0;
            }

            if (dryRun || (!yes && !mayAsk))
            {
                output.WriteLine($"Cueline Voice is installed. This would start {program}.");

                if (dryRun)
                    return 0;

                output.WriteLine("Nothing was started: there is nobody to ask. Run it again with --yes.");

                return 1;
            }

            return await StartAsync(program);
        }

        var folder = ProgramFolder();

        output.WriteLine($"Cueline Voice {_release.Version} reads narration on this computer.");
        output.WriteLine($"  needs      {VoiceAdvisor.SystemNeed}, {VoiceAdvisor.MemoryNeed}");
        output.WriteLine($"             {VoiceAdvisor.GraphicsNeed}, {VoiceAdvisor.DriverNeed}");
        output.WriteLine($"             {VoiceAdvisor.DiskNeed} during installation, about 8.5 GB after it");

        // With an unfinished install on the disk, its own installer counts what is already there.
        if (Directory.Exists(Path.Combine(data, "runtime")))
            output.WriteLine("             an unfinished installation is in the data folder: its installer continues it");
        else if (await ShortfallAsync() is { } shortfall)
        {
            output.WriteLine($"Nothing was downloaded: {shortfall}.");

            return 1;
        }

        var size = VerifiedDownload.Megabytes(_release.Size);

        output.WriteLine($"  download   {_release.Url} ({size}), checked by SHA-256: the program (MIT)");
        output.WriteLine($"  program    {folder}");
        output.WriteLine($"  data       {data}");

        foreach (var line in LaterDownloads)
            output.WriteLine(line);

        output.WriteLine($"             every part and its licence: {Notices}");

        if (dryRun)
            return 0;

        // What --yes agrees to, said before anything is downloaded: there is no question after it.
        var agreed = $"--yes agrees to both downloads, the program ({size}) and about 7 GB, and to the licences above";

        if (yes)
            output.WriteLine($"{agreed}; nothing more is asked.");
        else if (mayAsk)
            output.WriteLine("It asks before each download: the program now, about 7 GB after this computer is checked.");

        if (!yes)
        {
            if (!mayAsk)
            {
                output.WriteLine($"Nothing was downloaded: there is nobody to ask. {agreed}: run it again with --yes only once you agree to them.");

                return 1;
            }

            if (!asking!.Confirm("Download?", fallback: false))
            {
                output.WriteLine("Nothing was downloaded.");

                return 1;
            }
        }

        var script = await DownloadAsync(folder);

        // Never by name: Windows looks in the current folder first.
        var powershell = ProgramStart.WindowsPowerShell;
        string[] arguments = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script];

        using var printed = new Echo(output);
        var code = await processes.RunAsync(powershell, arguments, "n", printed);

        if (printed.Saw(Unsuitable))
        {
            output.WriteLine("Cueline Voice cannot run on this computer, for the reasons above; it was not installed.");

            return 1;
        }

        if (code != Declined || !printed.Saw(Suitable))
            throw new CuelineException($"The installer of Cueline Voice ended with exit code {code}; see what it printed above.");

        output.WriteLine("The download is about 7 GB, from the sites and under the licences listed above.");

        if (!yes && !asking!.Confirm("Download and install?", fallback: false))
        {
            output.WriteLine("The large download was not started.");

            return 1;
        }

        output.Flush();
        code = await processes.RunAsync(powershell, arguments, "y", null);

        // The program's instructions for assistants: after a failure, run it once more; it resumes.
        if (code == Retry)
            code = await processes.RunAsync(powershell, arguments, "y", null);

        if (code != 0)
            throw new CuelineException(
                $"Cueline Voice was not installed (exit code {code}). Run cueline install cueline-voice again: the download continues.");

        return await StartAsync(program);
    }

    /// <summary>
    /// The program, its packages and every model file at its full size, as the program's own installer
    /// decides it. Anything less is an unfinished install, which running its installer again resumes.
    /// </summary>
    private bool Installed(string data, string program)
        => File.Exists(program)
            && File.Exists(Path.Combine(data, "runtime", "packages"))
            && (_release.Models ?? []).All(m => new FileInfo(Path.Combine(data, m.Path)) is { Exists: true } f && f.Length == m.Size);

    private string DataFolder()
        =>Path.GetFullPath(CuelineVoiceEngine.DataFolder(machine.Environment) ?? throw NoLocalData());

    private string ProgramFolder() => Path.Combine(LocalData(), "cueline", "voice", _release.Version);

    private string LocalData()
        => machine.Environment("LOCALAPPDATA") is { Length: > 0 } local
            ? local
            : throw NoLocalData();

    private static CuelineException NoLocalData()
        => new("LOCALAPPDATA is not set, so there is nowhere to install Cueline Voice.");

    private async Task<string?> ShortfallAsync()
    {
        var advice = await VoiceAdvisor.AdviseAsync(machine, Language.English);

        return advice.Suggestion is null
            ? advice.Options.First(v => v.Engine == CloudEngines.CuelineVoice).Why
            : null;
    }

    /// <summary>Downloads, checks and unpacks into a fresh folder; returns the path of <c>bootstrap.ps1</c>.</summary>
    private async Task<string> DownloadAsync(string folder)
    {
        var parent = Path.GetDirectoryName(folder)!;
        var fresh = Path.Combine(parent, $"{Guid.NewGuid():N}.part");
        var archive = fresh + ".zip";

        try
        {
            Directory.CreateDirectory(parent);
            await VerifiedDownload.DownloadAsync(
                http ?? VerifiedDownload.Client, _release.Url, archive, _release.Sha256, "sha256", _release.Size, CancellationToken.None);

            // Refuses an entry that points outside the folder.
            ZipFile.ExtractToDirectory(archive, fresh);

            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);

            Directory.Move(fresh, folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new CuelineException($"Cueline Voice could not be unpacked into {folder}: {ex.Message}");
        }
        finally
        {
            if (File.Exists(archive))
                File.Delete(archive);

            if (Directory.Exists(fresh))
                Directory.Delete(fresh, recursive: true);
        }

        // The archive holds one folder with the program in it.
        return new[] { folder }.Concat(Directory.GetDirectories(folder))
                .Select(f => Path.Combine(f, "bootstrap.ps1"))
                .FirstOrDefault(File.Exists)
            ?? throw new CuelineException($"The archive holds no bootstrap.ps1; see {folder}.");
    }

    private async Task<bool> RunningAsync(string program)
        => await processes.RunAsync(program, ["voices"], null, TextWriter.Null) == 0;

    private async Task<int> StartAsync(string program)
    {
        output.WriteLine("Starting Cueline Voice...");

        var ended = processes.Start(program);

        for (var waited = TimeSpan.Zero; waited < StartLimit; waited += StartWait)
        {
            if (await RunningAsync(program))
            {
                output.WriteLine($"Cueline Voice is running. {HowToStop(program)}");

                return 0;
            }

            if (ended() is { } code)
                throw new CuelineException($"Cueline Voice ended with exit code {code} while starting. Run {program} to see why.");

            await (delay ?? Task.Delay)(StartWait);
        }

        throw new CuelineException(
            $"Cueline Voice did not answer within {StartLimit.TotalMinutes:0} minutes. Look at its window, then run: cueline doctor");
    }

    private static string HowToStop(string program) => $"Close its window to stop it; start it again with {program}.";

    /// <summary>Passes on what the installer prints and keeps it, to read its verdict.</summary>
    private sealed class Echo(TextWriter output) : TextWriter
    {
        private readonly StringBuilder _seen = new();

        public override Encoding Encoding => output.Encoding;

        public override void WriteLine(string? value)
        {
            _seen.AppendLine(value);

            if (value is null || !value.StartsWith(Question, StringComparison.Ordinal))
                output.WriteLine(value);
        }

        public bool Saw(string start)
            => _seen.ToString().Split('\n').Any(l => l.StartsWith(start, StringComparison.Ordinal));
    }
}
