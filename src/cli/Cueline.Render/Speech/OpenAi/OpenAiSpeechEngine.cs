using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Cueline.Render.Speech;

/// <summary>
/// OpenAI's text to speech, called over its REST API: <c>"engine": "openai"</c>.
/// <para>
/// The voice is one of OpenAI's built-in voices (<c>marin</c>, <c>coral</c>, …), which speak every
/// language; the model is <see cref="DefaultModel"/> unless the voice says <c>"model"</c>. The language
/// being made, and the voice's <c>"style"</c>, are said to the model in <c>instructions</c>, so a short
/// sentence is not read in the wrong accent. Text only: no SSML and no word timings, so the lexicon's
/// <c>say</c> replacements reach it and its IPA does not. Needs <see cref="Secret.OpenAiKey"/>, looked
/// for only when something has to be said.
/// </para>
/// </summary>
internal sealed class OpenAiSpeechEngine : CloudSpeechEngine, IVoiceCatalog
{
    private const string Service = "OpenAI";
    private const string Api = "https://api.openai.com/v1/audio/speech";

    /// <summary>The model used when a voice names none: the one that takes instructions.</summary>
    public const string DefaultModel = "gpt-4o-mini-tts";

    /// <summary>The most text one request may carry, by OpenAI's documentation.</summary>
    public const int MaxCharacters = 4096;

    /// <summary>The built-in voices, by OpenAI's documentation; there is no endpoint that lists them.</summary>
    public static IReadOnlyList<string> Voices { get; } =
        ["alloy", "ash", "ballad", "coral", "echo", "fable", "onyx", "nova", "sage", "shimmer", "verse", "marin", "cedar"];

    /// <inheritdoc cref="OpenAiSpeechEngine"/>
    public OpenAiSpeechEngine(SpeechSecrets secrets, HttpClient? http = null, Func<TimeSpan, CancellationToken, Task>? wait = null)
        : base(Service, CloudEngines.OpenAi, secrets, http, wait)
    {
    }

    /// <inheritdoc />
    public override async Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(voice);

        var said = text.Trim();

        if (said.Length > MaxCharacters)
            throw new RenderException(
                $"{Service} reads at most {MaxCharacters} characters at a time, and a sentence for voice '{voice.Voice}' has {said.Length}. " +
                "Split it into shorter sentences.");

        var key = Secrets.Require(Secret.OpenAiKey, "<api-key>");
        var json = Body(said, voice, language).ToJsonString();

        using var response = await SendAsync(
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, Api);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                request.Content = CloudHttp.Json(json);

                return request;
            },
            cancellationToken);

        await ThrowIfFailedAsync(response, $"voice '{voice.Voice}'", (status, detail) => status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"{Service} refused the request for voice '{voice.Voice}' (HTTP {(int)status}): the key is wrong or not allowed to make speech. " +
                $"Check {Secret.OpenAiKey.Name}.{detail}",
            HttpStatusCode.TooManyRequests =>
                $"{Service} is still refusing requests {CloudHttp.GaveUp} (HTTP 429): too many at once, or the " +
                $"account's credit is used up. Wait, or add credit, and run again — what was said so far is cached.{detail}",
            HttpStatusCode.BadRequest =>
                $"{Service} did not accept voice '{voice.Voice}' (HTTP 400). Its voices are: {string.Join(", ", Voices)}.{detail}",
            _ => null,
        }, cancellationToken);

        await WriteAudioAsync(await response.Content.ReadAsByteArrayAsync(cancellationToken), outputPath, voice.Voice, cancellationToken);
    }

    /// <summary>What is sent for one sentence.</summary>
    internal static JsonObject Body(string text, VoiceChoice voice, Language language)
    {
        var model = voice.Model ?? DefaultModel;

        var body = new JsonObject
        {
            ["model"] = model,
            ["input"] = text,
            ["voice"] = voice.Voice,
            ["response_format"] = "mp3",
        };

        // The older tts-1 models take no instructions, by OpenAI's documentation.
        if (!model.StartsWith("tts-1", StringComparison.Ordinal))
            body["instructions"] = Instructions(language, voice.Style);

        if (voice.Rate is { } rate)
        {
            var (low, high) = CloudEngines.RateRange(CloudEngines.OpenAi);

            body["speed"] = Math.Clamp(Math.Round(SpeechRate.Multiplier(rate), 3), low, high);
        }

        return body;
    }

    /// <summary>The language, by its English name, and the style when the voice has one.</summary>
    internal static string Instructions(Language language, string? style)
    {
        string name;

        try
        {
            name = CultureInfo.GetCultureInfo(language).EnglishName;
        }
        catch (CultureNotFoundException)
        {
            name = language;
        }

        return $"Speak in {name}, as the narrator of a tutorial film: clear and natural.{(string.IsNullOrWhiteSpace(style) ? string.Empty : $" Style: {style.Trim()}.")}";
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<VoiceInfo>>(
            [.. Voices.Select(v => new VoiceInfo(v, "any", "OpenAI built-in voice; speaks every language"))]);
}
