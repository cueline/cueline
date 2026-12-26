using System.Net;

using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>A narrator is downloaded only after a person has read what it is and said yes.</summary>
public sealed class NarratorConsentTests : IDisposable
{
    private readonly TempFolder _temp = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Home => Path.Combine(_temp, "piper-home");

    public NarratorConsentTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: hundreds of megabytes would be downloaded and a licence accepted for someone who did not agree.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(true, "n\n", "Nothing was downloaded.")]
    [InlineData(false, "", "there is nobody to ask")]
    public async Task Without_a_yes_nothing_is_downloaded(bool interactive, string answer, string said)
    {
        var http = new FakeHttp();
        var output = new StringWriter();

        var exit = await Install.RunAsync(
            "piper", false, Machine(HostOs.Linux), _temp, output, ["--voice", "pl_PL-gosia-medium"], http.Client,
            new Terminal(new StringReader(answer), output, interactive));

        Assert.Equal(1, exit);
        Assert.Empty(http.Requests);
        Assert.All(
            ["publisher     rhasspy", "licence       CC0", "MB", "restrictions", said],
            part => Assert.Contains(part, output.ToString(), StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: with --yes there is no question; a file of the wrong size is still deleted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task With_a_yes_it_downloads_and_deletes_what_is_not_the_expected_file()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.OK, [1, 2, 3], "application/octet-stream");
        var machine = Machine(HostOs.MacOS);
        machine.Starting.Add("piper");

        var error = await Assert.ThrowsAsync<CuelineException>(() => Install.RunAsync(
            "piper", false, machine, _temp, new StringWriter(), ["--voice", "pl_PL-gosia-medium"], http.Client, asking: null));

        Assert.Single(http.Requests);
        Assert.Contains("3 bytes arrived", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(PiperTool.VoicesFolder(Home)));
    }

    /// <summary>
    /// Why: consent must be asked exactly when something is still to be downloaded.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_notice_is_empty_once_everything_is_there()
    {
        var folder = PiperTool.VoicesFolder(Home);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "pl_PL-gosia-medium.onnx"), "model", Ct);
        await File.WriteAllTextAsync(Path.Combine(folder, "pl_PL-gosia-medium.onnx.json"), "{}", Ct);

        Assert.Null(await Piper.NoticeAsync(Machine(HostOs.MacOS), ["pl_PL-gosia-medium"], new FakeHttp().Client, Ct));
    }

    /// <summary>
    /// Why: a yes given without knowing what is downloaded is no consent.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_fix_says_what_would_be_downloaded_before_asking()
    {
        File.WriteAllText(Path.Combine(_temp, "cueline.json"), """{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en_US-ljspeech-high" } } }""");
        var machine = Machine(HostOs.Linux);
        var output = new StringWriter();

        await Doctor.RunAsync(_temp, new Terminal(new StringReader("n\nn\nn\nn\n"), output, interactive: true), machine, fix: true);

        Assert.Contains("publisher     rhasspy", output.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(PiperTool.VoicesFolder(Home)));
    }

    /// <summary>
    /// Why: --dry-run says what would be installed and fetches nothing, under either name.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("voice")]
    [InlineData("cueline-voice")]
    public async Task A_dry_run_of_cueline_voice_downloads_nothing(string what)
    {
        var http = new FakeHttp();
        var machine = Machine(HostOs.Windows, new VoiceHardware(32L << 30, 100_000_000_000, "NVIDIA GeForce RTX 4070, 12282 MiB, 8.9, 581.29"));
        var output = new StringWriter();

        Assert.Equal(0, await Install.RunAsync(what, true, machine, _temp, output, [], http.Client));

        Assert.Contains(CuelineVoiceRelease.Pinned.Url, output.ToString(), StringComparison.Ordinal);
        Assert.Empty(http.Requests);
        Assert.Empty(machine.Ran);
        Assert.False(Directory.Exists(Path.Combine(_temp, "local")));
    }

    private FakeMachine Machine(HostOs os, VoiceHardware? hardware = null) => new(os)
    {
        Hardware = hardware,
        Variables = { [PiperTool.HomeVariable] = Home, ["LOCALAPPDATA"] = Path.Combine(_temp, "local") },
    };
}
