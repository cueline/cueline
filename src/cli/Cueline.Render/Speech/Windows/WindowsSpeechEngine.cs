using System.Text;
using System.Xml.Linq;

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// The voices installed in Windows: <c>"engine": "windows"</c>. Offline, free, no key, nothing to install.
/// <para>
/// Spoken through <c>Windows.Media.SpeechSynthesis</c>, which sees the voices Windows adds under Settings
/// (the classic SAPI interface does not see most of them). That API is reached from Windows PowerShell 5.1,
/// part of every Windows, so that Cueline needs neither a Windows-only target framework nor a package.
/// </para>
/// <para>
/// It cannot switch language inside a sentence, and it is not asked when each word is said.
/// </para>
/// </summary>
internal sealed class WindowsSpeechEngine : ISpeechEngine, IVoiceCatalog
{
    /// <summary>What is said wherever Windows voices are chosen or used.</summary>
    public const string PublishingNotice =
        "Windows voices: Microsoft does not state clearly whether they may be used in published films; " +
        "check Microsoft's terms before publishing.";

    /// <summary>What a run on another system is told.</summary>
    public const string NeedsWindows = "the windows engine needs Windows";

    /// <summary>Where Windows gets more voices.</summary>
    public const string AddVoices = "Settings > Time & language > Speech > Add voices";

    /// <inheritdoc />
    public string Extension => "wav";

    /// <inheritdoc />
    public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        => SpeakAsync(text, new VoiceChoice(CloudEngines.Windows, voice), language, outputPath, cancellationToken);

    /// <inheritdoc />
    public Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
        => SynthesizeAsync(Ssml(SpokenLine.Text(text)), voice, outputPath, cancellationToken);

    /// <inheritdoc />
    public async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await SynthesizeAsync(Ssml(request.Line), request.Voice, request.OutputPath, cancellationToken);

        return SpeechResult.Nothing;
    }

    /// <inheritdoc />
    public SpeechCapabilities CapabilitiesFor(VoiceChoice voice)
        => new(Alias: true, Phonemes: true, Spell: true, SayAs: true, Pause: true, Emphasis: true);

    /// <inheritdoc />
    public string Preview(SpokenLine line, VoiceChoice voice, Language language) => Ssml(line);

    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        var said = await RunAsync(["list"], cancellationToken);

        return [.. Parse(said).Where(v => VoiceInfo.SameLanguage(v.Language, language)).OrderBy(v => v.Id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Whether <paramref name="voice"/>, as <c>cueline.json</c> writes it — <c>Paulina</c> or
    /// <c>Microsoft Paulina</c> — names <paramref name="installed"/>.
    /// </summary>
    public static bool Names(string voice, VoiceInfo installed)
    {
        ArgumentNullException.ThrowIfNull(installed);

        return string.Equals(voice, installed.Id, StringComparison.OrdinalIgnoreCase)
            || string.Equals(voice, Prefix + installed.Id, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The SSML for one paragraph. The language of the root element is left as <c>und</c> and filled in with
    /// the voice's own where the voice is found: another language there would choose another voice.
    /// </summary>
    internal static string Ssml(SpokenLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        XNamespace ns = "http://www.w3.org/2001/10/synthesis";

        return new XElement(
            ns + "speak",
            new XAttribute("version", "1.0"),
            new XAttribute(XNamespace.Xml + "lang", "und"),
            SsmlNodes.Content(line.Nodes, ns, SsmlNodes.Text)).ToString(SaveOptions.DisableFormatting);
    }

    private async Task SynthesizeAsync(string ssml, VoiceChoice voice, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var path = Path.GetFullPath(outputPath);
        var rate = voice.Rate is { } asked ? SpeechRate.Multiplier(asked) : 1;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var said = await RunAsync(
            ["speak", voice.Voice, rate.ToString(System.Globalization.CultureInfo.InvariantCulture), path, ssml],
            cancellationToken);

        // Anything printed by "speak" is the list of the voices there are, instead of the one asked for.
        if (Parse(said) is { Count: > 0 } installed)
            throw new RenderException(
                $"The Windows voice '{voice.Voice}' is not installed. Installed: " +
                $"{string.Join(", ", installed.Select(v => $"{v.Id} ({v.Language})"))}. Add voices in {AddVoices}.");

        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new RenderException($"Windows wrote no audio for voice '{voice.Voice}'.");
    }

    /// <summary>One voice a line: its name, language and gender, separated by tabs.</summary>
    private static List<VoiceInfo> Parse(string said)
        => [.. said.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split('\t'))
            .Where(p => p.Length == 3)
            .Select(p => new VoiceInfo(
                p[0].StartsWith(Prefix, StringComparison.Ordinal) ? p[0][Prefix.Length..] : p[0],
                p[1],
                VoiceInfo.Describe(p[0], p[2].ToLowerInvariant())))];

    private static Task<string> RunAsync(IReadOnlyList<string> input, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            throw new RenderException($"Cannot speak: {NeedsWindows}. Choose another engine in \"voices\" on this machine.");

        return ExternalTool.RunAsync(
            ProgramStart.WindowsPowerShell,
            ["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(Script))],
            string.Join('\n', input),
            cancellationToken);
    }

    private const string Prefix = "Microsoft ";

    // No cmdlets: a PSModulePath inherited from PowerShell 7 can keep 5.1 from loading even its own.
    // Everything that varies comes over standard input, so no text or path is ever part of a command.
    private const string Script = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        try {
            $utf8 = [Text.UTF8Encoding]::new($false)
            $in = [IO.StreamReader]::new([Console]::OpenStandardInput(), $utf8)
            $out = [IO.StreamWriter]::new([Console]::OpenStandardOutput(), $utf8)
            [void][Reflection.Assembly]::LoadWithPartialName('System.Runtime.WindowsRuntime')
            [void][Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
            $voices = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices
            $mode = $in.ReadLine()
            $found = $null
            if ($mode -eq 'speak') {
                $name = $in.ReadLine()
                $rate = [double]::Parse($in.ReadLine(), [Globalization.CultureInfo]::InvariantCulture)
                $path = $in.ReadLine()
                $ssml = $in.ReadToEnd()
                foreach ($v in $voices) {
                    if ($v.DisplayName -eq $name -or $v.DisplayName -eq "Microsoft $name") { $found = $v; break }
                }
            }
            if ($null -eq $found) {
                foreach ($v in $voices) { $out.WriteLine("$($v.DisplayName)`t$($v.Language)`t$($v.Gender)") }
                $out.Flush()
                exit 0
            }
            $synthesizer = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::new()
            $synthesizer.Voice = $found
            $synthesizer.Options.SpeakingRate = $rate
            $ssml = [regex]::new('xml:lang="und"').Replace($ssml, "xml:lang=`"$($found.Language)`"", 1)
            $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods().Where({
                $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
            $task = $asTask.MakeGenericMethod([Windows.Media.SpeechSynthesis.SpeechSynthesisStream]).Invoke($null, @($synthesizer.SynthesizeSsmlToStreamAsync($ssml)))
            $audio = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($task.GetAwaiter().GetResult())
            $file = [IO.File]::Create($path)
            try { $audio.CopyTo($file) } finally { $file.Dispose() }
        } catch {
            [Console]::Error.WriteLine($_.Exception.Message)
            exit 1
        }
        """;
}
