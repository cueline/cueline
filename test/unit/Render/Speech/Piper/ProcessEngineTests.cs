using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>A project's own speech program: what it is handed, and the clean exit that wrote no audio.</summary>
public sealed class ProcessEngineTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>
    /// A shell line for this machine, with <c>{voice}</c> and <c>{out}</c> left for the engine to fill. Unquoted on
    /// Windows: each argument is passed as it is, and cmd reads an escaped quote as part of the path.
    /// </summary>
    private static EngineConfig Shell(string windows, string elsewhere)
        => OperatingSystem.IsWindows()
            ? new EngineConfig("cmd.exe", ["/d", "/c", windows], ".wav")
            : new EngineConfig("/bin/sh", ["-c", elsewhere], ".wav");

    /// <summary>Why: the voice and the output path are put where the project's arguments say, and the folder is made first.</summary>
    [Fact]
    public async Task The_voice_and_the_output_go_where_the_arguments_say()
    {
        var output = Path.Combine(_folder, "clips", "01.wav");
        var engine = new ProcessEngine(Shell("echo {voice}>{out}", "echo {voice} > \"{out}\""));

        await engine.SpeakAsync("Hello.", "my-voice", Language.Parse("en"), output, Ct);

        Assert.Equal("my-voice", File.ReadAllText(output).Trim());
        Assert.Equal(".wav", engine.Extension);
    }

    /// <summary>
    /// Why: a program that exits cleanly having written nothing is the costliest failure — the empty clip
    /// would be cached as real and the film would have a silent gap.
    /// </summary>
    [Fact]
    public async Task A_clean_exit_with_no_audio_is_a_failure()
    {
        var output = Path.Combine(_folder, "01.wav");
        var engine = new ProcessEngine(Shell("rem {out}", "true {out}"));

        var error = await Assert.ThrowsAsync<RenderException>(() => engine.SpeakAsync("Hello.", "my-voice", Language.Parse("en"), output, Ct));

        Assert.Contains("wrote no audio for voice 'my-voice' (en)", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: an empty file is no audio either.</summary>
    [Fact]
    public async Task An_empty_file_is_no_audio()
    {
        var output = Path.Combine(_folder, "01.wav");
        var engine = new ProcessEngine(Shell("type nul >{out}", ": > \"{out}\""));

        await Assert.ThrowsAsync<RenderException>(() => engine.SpeakAsync("Hello.", "my-voice", Language.Parse("en"), output, Ct));
    }

    /// <summary>Why: an engine is never made without its settings.</summary>
    [Fact]
    public void An_engine_needs_its_settings()
        => Assert.Throws<ArgumentNullException>(() => new ProcessEngine(null!));
}
