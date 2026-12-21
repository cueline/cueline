using System.Net;

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// What every built-in speech service has in common: its key looked up only when a sentence has to
/// be said, one shared client, patience while the service is busy, and MP3 written to the clip.
/// </summary>
internal abstract class CloudSpeechEngine : ISpeechEngine
{
    /// <inheritdoc cref="CloudSpeechEngine"/>
    /// <param name="serviceName">The service's name in messages: "Azure Speech", "ElevenLabs".</param>
    /// <param name="engineName">The name a voice uses for it in <c>cueline.json</c>: one of <see cref="CloudEngines.Names"/>.</param>
    /// <param name="secrets">Where the key is.</param>
    /// <param name="http">The process's shared client when <c>null</c>.</param>
    /// <param name="wait">A real wait between attempts when <c>null</c>.</param>
    private protected CloudSpeechEngine(
        string serviceName, string engineName, SpeechSecrets secrets, HttpClient? http, Func<TimeSpan, CancellationToken, Task>? wait)
    {
        ServiceName = serviceName;
        EngineName = engineName;
        Secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        Http = http ?? CloudHttp.Shared;
        Wait = wait ?? CloudHttp.Wait;
    }

    /// <summary>What every built-in service writes, without the dot.</summary>
    public string Extension => "mp3";

    /// <summary>The service's name in messages.</summary>
    private protected string ServiceName { get; }

    /// <summary>The name a voice uses for this engine in <c>cueline.json</c>.</summary>
    private protected string EngineName { get; }

    /// <summary>Where the keys are.</summary>
    private protected SpeechSecrets Secrets { get; }

    /// <summary>How the service is reached.</summary>
    private protected HttpClient Http { get; }

    /// <summary>How to wait between attempts.</summary>
    private protected Func<TimeSpan, CancellationToken, Task> Wait { get; }

    /// <summary>Says one paragraph into a file with the voice's name alone.</summary>
    public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        => SpeakAsync(text, new VoiceChoice(EngineName, voice), language, outputPath, cancellationToken);

    /// <summary>Says one paragraph into a file, with whatever else the project chose for the voice.</summary>
    public abstract Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken);

    /// <inheritdoc cref="ISpeechEngine.CapabilitiesFor"/>
    public virtual SpeechCapabilities CapabilitiesFor(VoiceChoice voice) => SpeechCapabilities.None;

    /// <inheritdoc cref="ISpeechEngine.Preview"/>
    public virtual string Preview(SpokenLine line, VoiceChoice voice, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);

        return line.PlainText;
    }

    /// <inheritdoc cref="ISpeechEngine.SpeakAsync(SpeechRequest, CancellationToken)"/>
    public virtual async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await SpeakAsync(request.Line.PlainText, request.Voice, request.Language, request.OutputPath, cancellationToken);

        return SpeechResult.Nothing;
    }

    /// <summary>Sends a request to the service, again while it is busy; see <see cref="CloudHttp"/>.</summary>
    private protected Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> request, CancellationToken cancellationToken)
        => CloudHttp.SendAsync(Http, request, ServiceName, Wait, cancellationToken);

    /// <summary>Writes what came back, and refuses to call nothing a clip.</summary>
    private protected Task WriteAudioAsync(byte[] audio, string outputPath, string voice, CancellationToken cancellationToken)
        => CloudHttp.WriteAudioAsync(audio, outputPath, ServiceName, voice, cancellationToken);

    /// <summary>
    /// Refuses a paragraph the service would not take because of something the lexicon or a bracket
    /// added: a 400 for a paragraph with <paramref name="risky"/> parts names them.
    /// </summary>
    private protected async Task ThrowIfSsmlRejectedAsync(
        HttpResponseMessage response, string voice, IReadOnlyList<string>? risky, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest && risky is { Count: > 0 })
            throw new SsmlRejectedException(ServiceName, voice, risky, await CloudHttp.DetailAsync(response, cancellationToken));
    }

    /// <summary>
    /// Throws for an answer that is not a success: the service's own explanation of the status, from
    /// <paramref name="explain"/> (given the status and what the service said), or a plain "failed".
    /// </summary>
    private protected async Task ThrowIfFailedAsync(
        HttpResponseMessage response, string what, Func<HttpStatusCode, string, string?> explain, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var detail = await CloudHttp.DetailAsync(response, cancellationToken);

        throw new RenderException(
            explain(response.StatusCode, detail) ?? $"{ServiceName} failed (HTTP {(int)response.StatusCode}) asking for {what}.{detail}");
    }
}
