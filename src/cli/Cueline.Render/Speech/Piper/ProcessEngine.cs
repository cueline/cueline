namespace Cueline.Render.Speech;

/// <summary>
/// A speech engine that is a program on the machine — Piper, or anything else that reads text and
/// writes a file — added with a few lines of configuration and no code.
/// </summary>
internal sealed class ProcessEngine(EngineConfig config) : ISpeechEngine
{
    private readonly EngineConfig _config = config ?? throw new ArgumentNullException(nameof(config));

    /// <inheritdoc />
    public string Extension => _config.Extension;

    /// <inheritdoc />
    public async Task SpeakAsync(
        string text,
        string voice,
        Language language,
        string outputPath,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // Piper by its bare name runs what 'cueline install piper' put down, when it is there — with
        // no PATH to edit and no full path in cueline.json. The voice keeps its name everywhere else,
        // the speech cache included, so where the model lies never changes which clip is which.
        var (command, model) = _config.FindsInstalledPiper
            ? PiperTool.Resolve(_config.Command, voice, _config.WorkingDirectory, PiperTool.Home())
            : (_config.Command, voice);

        await ExternalTool.RunAsync(
            command, Arguments(model, outputPath), text, cancellationToken, _config.WorkingDirectory);

        // A program that exits cleanly having written nothing is the failure that costs the most:
        // the file is cached as if it were real, and the film comes out with a silent gap that
        // nobody can explain months later.
        if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
            throw new RenderException(
                $"'{command}' finished without an error but wrote no audio for voice '{voice}' " +
                $"({language}). Check that the voice exists and that the model it needs is installed" +
                (_config.FindsInstalledPiper ? $": cueline install piper --voice {voice}" : "."));
    }

    private IReadOnlyList<string> Arguments(string voice, string outputPath)
        => [.. _config.Args.Select(a => a
            .Replace("{voice}", voice, StringComparison.Ordinal)
            .Replace("{out}", outputPath, StringComparison.Ordinal))];
}
