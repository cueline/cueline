using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// Azure AI Speech, called over its REST API: <c>"engine": "azure"</c>.
/// <para>
/// Needs a key and the region of the Speech resource it belongs to —
/// <see cref="Secret.AzureKey"/> and <see cref="Secret.AzureRegion"/>. Both are looked for only when
/// a sentence actually has to be said, so a film whose every clip is already cached renders on
/// a machine that has neither.
/// </para>
/// </summary>
internal sealed partial class AzureSpeechEngine : CloudSpeechEngine, IVoiceCatalog
{
    private const string Service = "Azure Speech";

    /// <summary>
    /// MP3, 24 kHz mono at 96 kbit/s — the same as a project's own Azure script is commonly told to
    /// ask for, so a clip made either way sounds the same.
    /// </summary>
    public const string OutputFormat = "audio-24khz-96kbitrate-mono-mp3";

    /// <inheritdoc cref="AzureSpeechEngine"/>
    public AzureSpeechEngine(SpeechSecrets secrets, HttpClient? http = null, Func<TimeSpan, CancellationToken, Task>? wait = null)
        : base(Service, CloudEngines.Azure, secrets, http, wait)
    {
    }

    /// <inheritdoc />
    public override async Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        await SpeakSsmlAsync(Ssml(text, voice, language), voice, outputPath, risky: null, cancellationToken);
    }

    private async Task SpeakSsmlAsync(
        string ssml, VoiceChoice voice, string outputPath, IReadOnlyList<string>? risky, CancellationToken cancellationToken)
    {
        var (key, region) = Credentials();

        using var response = await SendAsync(
            () =>
            {
                var request = Request(HttpMethod.Post, $"https://{region}.tts.speech.microsoft.com/cognitiveservices/v1", key);

                request.Headers.Add("X-Microsoft-OutputFormat", OutputFormat);
                request.Content = CloudHttp.Utf8(ssml, "application/ssml+xml");

                return request;
            },
            cancellationToken);

        await ThrowIfSsmlRejectedAsync(response, voice.Voice, risky, cancellationToken);

        await Check(response, $"voice '{voice.Voice}'", cancellationToken);

        await WriteAudioAsync(await response.Content.ReadAsByteArrayAsync(cancellationToken), outputPath, voice.Voice, cancellationToken);
    }

    /// <summary>
    /// What Azure does beyond text, by Microsoft's SSML documentation: <c>sub</c>, <c>phoneme</c>,
    /// spelling (<c>say-as characters</c>, every locale), dates and numbers, and <c>break</c> for every
    /// voice; <c>lang</c> only for multilingual voices ("Non-multilingual voices don't support the
    /// lang element by design"); <c>emphasis</c> only for the three voices that have it.
    /// </summary>
    public override SpeechCapabilities CapabilitiesFor(VoiceChoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);

        return new SpeechCapabilities(
            Alias: true,
            Phonemes: true,
            Spell: true,
            Language: IsMultilingual(voice.Voice),
            SayAs: true,
            Pause: true,
            Emphasis: EmphasisVoices.Contains(voice.Voice, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The voices Azure stresses single words for — the only ones, by its documentation.</summary>
    internal static readonly string[] EmphasisVoices = ["en-US-GuyNeural", "en-US-DavisNeural", "en-US-JaneNeural"];

    /// <summary>
    /// A voice that reads several languages — <c>en-US-AvaMultilingualNeural</c>, a Dragon HD voice, or
    /// a Dragon voice such as <c>pl-PL-Agnieszka:DragonLatestNeural</c>, which Microsoft lists as multilingual.
    /// </summary>
    internal static bool IsMultilingual(string voice)
        => voice.Contains("Multilingual", StringComparison.OrdinalIgnoreCase) || voice.Contains(":Dragon", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override string Preview(SpokenLine line, VoiceChoice voice, Language language) => Ssml(line, voice, language);

    /// <inheritdoc />
    public override async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var ssml = Ssml(request.Line, request.Voice, request.Language);

        // The real-time REST call says nothing about words (word boundaries come from it only over the
        // Speech SDK's WebSocket, which Cueline does not use). Asked for timings, the paragraph goes
        // through the batch synthesis API instead: the same SSML, voice and audio format, said within
        // seconds to a couple of minutes, with each word's offset beside the audio. Only then — a
        // project that does not ask keeps the quick call it always had.
        if (request.WordTimings)
            return new SpeechResult(await BatchAsync(ssml, request.Voice, request.OutputPath, request.Line.Risky, cancellationToken));

        await SpeakSsmlAsync(ssml, request.Voice, request.OutputPath, request.Line.Risky, cancellationToken);

        return SpeechResult.Nothing;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        var (key, region) = Credentials();

        using var response = await SendAsync(
            () => Request(HttpMethod.Get, $"https://{region}.tts.speech.microsoft.com/cognitiveservices/voices/list", key),
            cancellationToken);

        await Check(response, "the list of voices", cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        var voices = new List<VoiceInfo>();

        foreach (var voice in document.RootElement.EnumerateArray())
        {
            var locale = JsonFields.Text(voice, "Locale");

            if (!VoiceInfo.SameLanguage(locale, language))
                continue;

            var styles = voice.TryGetProperty("StyleList", out var list) && list.ValueKind == JsonValueKind.Array
                ? string.Join(", ", list.EnumerateArray().Select(s => s.GetString()))
                : string.Empty;

            voices.Add(new VoiceInfo(
                JsonFields.Text(voice, "ShortName"),
                locale,
                VoiceInfo.Describe(JsonFields.Text(voice, "Gender"), JsonFields.Text(voice, "LocalName"), styles.Length > 0 ? $"styles: {styles}" : null)));
        }

        return voices;
    }

    /// <summary>
    /// The key and its region, from one source, with the region checked before it goes anywhere.
    /// <para>
    /// <b>The region is never repeated back.</b> It becomes part of a host name, and the commonest
    /// mistake is pasting the key into it; echoed or looked up, the key would end up in a log.
    /// </para>
    /// </summary>
    private (string Key, string Region) Credentials()
    {
        var (key, region) = Secrets.RequirePair(Secret.AzureKey, Secret.AzureRegion, "<key>", "westeurope");

        return RegionProblem(region) is { } problem ? throw new RenderException(problem) : (key, region.ToLowerInvariant());
    }

    /// <summary>What is wrong with a region read from the keys — without showing it, in case it is a key — or <c>null</c>.</summary>
    internal static string? RegionProblem(string region)
        => IsRegion(region.ToLowerInvariant())
            ? null
            : $"{Secret.AzureRegion.Name} does not hold a region name (its value is not shown, in case it is a key). " +
              "A region is one word such as \"westeurope\" or \"eastus2\" — the Location on the resource's " +
              $"\"Keys and Endpoint\" page, not KEY 1 or KEY 2. Check that {Secret.AzureKey.Name} and " +
              $"{Secret.AzureRegion.Name} are not swapped.";

    /// <summary>Whether a value can be an Azure region: letters, at most one digit at the end, at most 24 characters.</summary>
    internal static bool IsRegion(string value) => RegionPattern().IsMatch(value);

    private static HttpRequestMessage Request(HttpMethod method, string url, string key)
    {
        var request = new HttpRequestMessage(method, url);

        request.Headers.Add("Ocp-Apim-Subscription-Key", key);

        return request;
    }

    private Task Check(HttpResponseMessage response, string what, CancellationToken cancellationToken)
        => ThrowIfFailedAsync(response, what, (status, detail) => status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"{ServiceName} refused the key (HTTP {(int)status}) asking for {what}. Check {Secret.AzureKey.Name}, and that " +
                $"{Secret.AzureRegion.Name} is the region the Speech resource was made in — a key only works in its " +
                "own region.",
            HttpStatusCode.BadRequest =>
                $"{ServiceName} did not accept the request for {what} (HTTP 400). Usually the voice does not exist or does " +
                $"not have the style asked for; 'cueline voices --lang <code>' lists the voices.{detail}",
            HttpStatusCode.TooManyRequests =>
                $"{ServiceName} is still refusing requests {CloudHttp.GaveUp} (HTTP 429). The free tier allows " +
                "20 requests a minute; wait a minute and run again — what was said so far is cached.",
            _ => null,
        }, cancellationToken);

    [GeneratedRegex("^[a-z]{4,23}[0-9]?$", RegexOptions.CultureInvariant)]
    private static partial Regex RegionPattern();
}
