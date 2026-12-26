using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

using Cueline.Cli;
using Cueline.Cli.Installers;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline install cueline-voice</c> with the network and every process faked, and all its folders
/// under a temporary one.
/// </summary>
public sealed class CuelineVoiceInstallerTests : IDisposable
{
    private readonly TempFolder _temp = new TempFolder().Created();
    private readonly StringWriter _output = new();
    private readonly FakeHttp _http = new();
    private readonly FakeProcesses _processes = new();

    private string Local => Path.Combine(_temp, "local");

    private string Data => Path.Combine(_temp, "data");

    private string ProgramFolder => Path.Combine(Local, "cueline", "voice", "9.9.9");

    private string Program => Path.Combine(Data, "cueline-voice.exe");

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: a Windows program would be downloaded to a computer that cannot run it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Elsewhere_than_Windows_nothing_is_installed()
    {
        var installer = new CuelineVoiceInstaller(Machine(HostOs.Linux), _output, _processes, _http.Client);

        Assert.Equal(1, await installer.InstallAsync(false, true, null));
        Assert.Contains("Windows only", _output.ToString(), StringComparison.Ordinal);
        AssertNothingDone();
    }

    /// <summary>
    /// Why: a run with nobody to ask would download and start a program nobody agreed to.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(false, false, 1)]
    public async Task A_dry_run_or_nobody_to_ask_only_prints_the_plan(bool dryRun, bool yes, int expected)
    {
        var installer = Installer(Release(Archive()));
        var nobody = new Terminal(new StringReader(string.Empty), _output, false);

        Assert.Equal(expected, await installer.InstallAsync(dryRun, yes, nobody));

        var printed = _output.ToString();
        Assert.Contains("https://example.test/voice.zip", printed, StringComparison.Ordinal);
        Assert.Contains(ProgramFolder, printed, StringComparison.Ordinal);
        Assert.Equal(!dryRun, printed.Contains("--yes", StringComparison.Ordinal));
        AssertNothingDone();
    }

    /// <summary>
    /// Why: a declined question would still download.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_first_consent_declined_downloads_nothing()
    {
        var installer = Installer(Release(Archive()));

        Assert.Equal(1, await installer.InstallAsync(false, false, Answers("n")));
        Assert.Contains("Nothing was downloaded.", _output.ToString(), StringComparison.Ordinal);
        AssertNothingDone();
    }

    /// <summary>
    /// Why: a replaced or damaged archive would be unpacked and run.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(1, "0000000000000000000000000000000000000000000000000000000000000000", "SHA-256")]
    [InlineData(2, null, "bytes arrived")]
    public async Task A_wrong_size_or_hash_is_rejected_and_nothing_is_extracted(int sizeFactor, string? hash, string why)
    {
        var archive = Archive();
        var release = Release(archive);
        release = release with { Size = release.Size * sizeFactor, Sha256 = hash ?? release.Sha256 };

        var error = await Assert.ThrowsAsync<CuelineException>(() => Installer(release).InstallAsync(false, true, null));

        Assert.Contains(why, error.Message, StringComparison.Ordinal);
        AssertNothingLeft();
    }

    /// <summary>
    /// Why: an archive would write files anywhere on the computer.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task An_entry_pointing_outside_the_folder_is_rejected()
    {
        var installer = Installer(Release(Archive("bootstrap.ps1", "../outside.txt")));

        var error = await Assert.ThrowsAsync<CuelineException>(() => installer.InstallAsync(false, true, null));

        Assert.Contains("could not be unpacked", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_temp, "outside.txt", SearchOption.AllDirectories));
        AssertNothingLeft();
    }

    /// <summary>
    /// Why: a computer that cannot run the program would download it anyway.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_computer_the_installer_refuses_is_told_why_and_stops()
    {
        _processes.Bootstrap.Enqueue((4, ["NO - this computer cannot run it:", "  - the graphics card is too old"]));

        Assert.Equal(1, await Installer(Release(Archive())).InstallAsync(false, true, null));

        Assert.Contains("the graphics card is too old", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal("n", Assert.Single(_processes.Ran).Input);
        Assert.Empty(_processes.Started);
    }

    /// <summary>
    /// Why: the large download would start although it was declined.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_second_consent_declined_stops_before_the_large_download()
    {
        _processes.Bootstrap.Enqueue((4, ["YES - this computer can run it", "Continue? [y/N]"]));

        Assert.Equal(1, await Installer(Release(Archive())).InstallAsync(false, false, Answers("y", "n")));

        var printed = _output.ToString();
        Assert.Contains("The large download was not started.", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("Continue? [y/N]", printed, StringComparison.Ordinal);
        Assert.Equal("n", Assert.Single(_processes.Ran).Input);
        Assert.Empty(_processes.Started);
    }

    /// <summary>
    /// Why: a card sold as 12 GB reports less and would be refused.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_card_with_12227_MiB_is_accepted_installed_and_started()
    {
        _processes.Bootstrap.Enqueue((4, ["YES - this computer can run it"]));
        _processes.Bootstrap.Enqueue((0, []));
        _processes.Answers.Enqueue(0);

        Assert.Equal(0, await Installer(Release(Archive())).InstallAsync(false, true, null));

        Assert.True(File.Exists(Path.Combine(ProgramFolder, "bootstrap.ps1")));
        Assert.Equal(["n", "y"], _processes.Ran.Where(r => r.Input is not null).Select(r => r.Input));
        Assert.Equal(Program, Assert.Single(_processes.Started));
    }

    /// <summary>
    /// Why: every run would download and unpack over an installed program.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_installed_program_is_not_downloaded_again(bool running)
    {
        PutInstalled();
        _processes.Answers.Enqueue(running ? 0 : 1);
        _processes.Answers.Enqueue(0);

        Assert.Equal(0, await Installer(Release(Archive())).InstallAsync(false, true, null));

        Assert.Empty(_http.Requests);
        Assert.Equal(running ? 0 : 1, _processes.Started.Count);
        Assert.All(_processes.Ran, r => Assert.Equal(Program, r.Program));
    }

    /// <summary>
    /// Why: the installer would wait for ever or report success for a program that never started.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_program_that_never_answers_ends_in_a_clear_error()
    {
        PutInstalled();

        var error = await Assert.ThrowsAsync<CuelineException>(() => Installer(Release(Archive())).InstallAsync(false, true, null));

        Assert.Contains("did not answer within 3 minutes", error.Message, StringComparison.Ordinal);
        Assert.Contains("cueline doctor", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: --yes answers both questions in advance, so the person has to be told what it agrees to, and where it comes from, first.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(true, false, "huggingface.co")]
    [InlineData(false, false, "agrees to both downloads")]
    [InlineData(false, true, "agrees to both downloads")]
    public async Task What_is_downloaded_from_where_and_what_yes_agrees_to_is_said(bool dryRun, bool yes, string said)
    {
        // Refused by the computer check: the text is what is looked at.
        _processes.Bootstrap.Enqueue((4, ["NO - this computer cannot run it"]));
        var installer = Installer(Release(Archive()));

        await installer.InstallAsync(dryRun, yes, new Terminal(new StringReader(string.Empty), _output, false));

        var printed = _output.ToString();
        Assert.Contains(said, printed, StringComparison.Ordinal);

        foreach (var named in new[] { "github.com", "releases.astral.sh", "download.pytorch.org", "pypi.org", "huggingface.co", "THIRD-PARTY-NOTICES.md" })
            Assert.Contains(named, printed, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an install cut off during the model download would be started as if complete, or a complete one downloaded again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData(-1L, false)]
    [InlineData(3L, false)]
    public async Task Installed_means_every_model_file_at_its_full_size(long? secondSize, bool installed)
    {
        PutInstalled();
        Directory.CreateDirectory(Path.Combine(Data, "models"));
        File.WriteAllBytes(Path.Combine(Data, "models", "a.bin"), new byte[5]);
        var actual = secondSize ?? 7;

        if (actual >= 0)
            File.WriteAllBytes(Path.Combine(Data, "models", "b.bin"), new byte[actual]);

        var release = Release(Archive()) with { Models = [new("models/a.bin", 5), new("models/b.bin", 7)] };
        _processes.Bootstrap.Enqueue((4, ["YES - this computer can run it"]));
        _processes.Bootstrap.Enqueue((0, []));

        // Not running at first, answering once started.
        if (installed)
            _processes.Answers.Enqueue(1);

        _processes.Answers.Enqueue(0);

        Assert.Equal(0, await Installer(release).InstallAsync(false, true, null));

        Assert.Equal(installed ? [] : ["n", "y"], _processes.Ran.Where(r => r.Input is not null).Select(r => r.Input!).ToArray());
        Assert.Equal(!installed, _output.ToString().Contains("its installer continues it", StringComparison.Ordinal));
        Assert.Equal(Program, Assert.Single(_processes.Started));
    }

    private FakeMachine Machine(HostOs os)
    {
        var machine = new FakeMachine(os)
        {
            Hardware = new VoiceHardware(32L << 30, 100_000_000_000, "NVIDIA GeForce RTX 4070, 12227 MiB, 8.9, 581.29"),
        };
        machine.Variables["LOCALAPPDATA"] = Local;
        machine.Variables[CuelineVoiceEngine.DataVariable] = Data;

        return machine;
    }

    private CuelineVoiceInstaller Installer(CuelineVoiceRelease release)
        => new(Machine(HostOs.Windows), _output, _processes, _http.Client, release, _ => Task.CompletedTask);

    private Terminal Answers(params string[] lines)
        => new(new StringReader(string.Join('\n', lines) + "\n"), _output, true);

    private CuelineVoiceRelease Release(byte[] archive)
    {
        _http.Answer(HttpStatusCode.OK, archive, "application/zip");

        return new CuelineVoiceRelease(
            "9.9.9", "https://example.test/voice.zip", archive.Length, Convert.ToHexString(SHA256.HashData(archive)));
    }

    private static byte[] Archive(params string[] entries)
    {
        using var stream = new MemoryStream();

        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries.Length > 0 ? entries : ["bootstrap.ps1"])
            {
                using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
                writer.Write("# test");
            }
        }

        return stream.ToArray();
    }

    private void PutInstalled()
    {
        Directory.CreateDirectory(Path.Combine(Data, "runtime"));
        File.WriteAllText(Path.Combine(Data, "runtime", "packages"), string.Empty);
        File.WriteAllText(Program, string.Empty);
    }

    private void AssertNothingDone()
    {
        Assert.Empty(_http.Requests);
        Assert.Empty(_processes.Ran);
        Assert.Empty(_processes.Started);
        Assert.False(Directory.Exists(Local));
    }

    /// <summary>After a refused download: no program folder, no half-unpacked one, no archive, nothing run.</summary>
    private void AssertNothingLeft()
    {
        Assert.False(Directory.Exists(ProgramFolder));
        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(ProgramFolder)!));
        Assert.Empty(_processes.Ran);
    }

    /// <summary>
    /// Records what would have been run. The installer script answers from <see cref="Bootstrap"/>, the
    /// program from <see cref="Answers"/>, and says "not running" once those are used up.
    /// </summary>
    private sealed class FakeProcesses : ICuelineVoiceProcesses
    {
        public Queue<(int Code, string[] Lines)> Bootstrap { get; } = new();

        public Queue<int> Answers { get; } = new();

        public List<(string Program, string? Input)> Ran { get; } = [];

        public List<string> Started { get; } = [];

        public Task<int> RunAsync(string program, IReadOnlyList<string> arguments, string? input, TextWriter? output)
        {
            Ran.Add((program, input));

            if (arguments is ["voices"])
                return Task.FromResult(Answers.Count > 0 ? Answers.Dequeue() : 1);

            var (code, lines) = Bootstrap.Dequeue();

            foreach (var line in lines)
                output?.WriteLine(line);

            return Task.FromResult(code);
        }

        public Func<int?> Start(string program)
        {
            Started.Add(program);

            return () => null;
        }
    }
}
