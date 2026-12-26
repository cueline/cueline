using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary><c>cueline doctor</c> with a <c>windows</c> voice: whether that voice is installed.</summary>
public sealed class DoctorWindowsVoiceTests : IDisposable
{
    private readonly TempFolder root = new TempFolder().Created();

    public void Dispose() => root.Dispose();

    [Fact]
    public async Task An_installed_voice_is_found_by_its_full_name()
    {
        var text = await DoctorAsync("microsoft paulina", new FakeMachine(HostOs.Windows)
        {
            WindowsVoices = [new("Paulina", "pl-PL", "female")],
        });

        Assert.Contains("windows          found  Paulina (pl-PL)", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_voice_fails_and_lists_the_installed_ones()
    {
        var text = await DoctorAsync("Zira", new FakeMachine(HostOs.Windows)
        {
            WindowsVoices = [new("Paulina", "pl-PL", "female"), new("Adam", "pl-PL", "male")],
        });

        Assert.Contains("windows          MISSING — the voice Zira is not installed; installed: Paulina (pl-PL), Adam (pl-PL)", text, StringComparison.Ordinal);
        Assert.Contains("add the voice in Settings", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Voices_that_cannot_be_listed_are_a_warning()
    {
        var text = await DoctorAsync("Paulina", new FakeMachine(HostOs.Windows));

        Assert.Contains("windows          WARNING", text, StringComparison.Ordinal);
    }

    /// <summary>Why: a broken speech system is a finding of doctor's, not its crash; Ctrl+C still stops it.</summary>
    [Fact]
    public async Task A_listing_that_fails_is_a_failed_check_and_a_cancellation_is_not()
    {
        var text = await DoctorAsync("Paulina", new FakeMachine(HostOs.Windows)
        {
            WindowsVoicesError = new InvalidOperationException("speech is broken"),
        });

        Assert.Contains("windows          FAILED", text, StringComparison.Ordinal);
        Assert.Contains("speech is broken", text, StringComparison.Ordinal);

        await Assert.ThrowsAsync<OperationCanceledException>(() => DoctorAsync("Paulina", new FakeMachine(HostOs.Windows)
        {
            WindowsVoicesError = new OperationCanceledException(),
        }));
    }

    [Fact]
    public async Task Away_from_Windows_it_fails()
    {
        var text = await DoctorAsync("Paulina", new FakeMachine(HostOs.Linux));

        Assert.Contains("windows          MISSING — the windows engine needs Windows", text, StringComparison.Ordinal);
    }

    private async Task<string> DoctorAsync(string voice, FakeMachine machine)
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), $$"""
            { "languages": ["pl"], "voices": { "pl": { "engine": "windows", "voice": "{{voice}}" } } }
            """);
        using var output = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        return output.ToString();
    }
}
