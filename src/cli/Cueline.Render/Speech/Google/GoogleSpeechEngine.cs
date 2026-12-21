using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// Google Cloud Text-to-Speech, called over its REST API: <c>"engine": "google"</c>.
/// <para>
/// The voice is a Google voice name — <c>en-US-Neural2-F</c>, <c>pl-PL-Wavenet-A</c>,
/// <c>en-US-Chirp3-HD-Charon</c> — and its language is read from the name. Signs in with
/// <see cref="Secret.GoogleKey"/>, an API key, when there is one; otherwise with the service account
/// whose key file <see cref="Secret.GoogleCredentials"/> names, Google's own convention.
/// </para>
/// </summary>
internal sealed partial class GoogleSpeechEngine : CloudSpeechEngine, IVoiceCatalog
{
    private const string Service = "Google Text-to-Speech";
    private const string Api = "https://texttospeech.googleapis.com/v1";

    /// <summary>The same service's beta, the only version that answers with timepoints.</summary>
    private const string BetaApi = "https://texttospeech.googleapis.com/v1beta1";
    private const string Scope = "https://www.googleapis.com/auth/cloud-platform";

    private readonly Func<DateTimeOffset> _now;
    private (string Token, DateTimeOffset Expires)? _token;

    /// <inheritdoc cref="GoogleSpeechEngine"/>
    public GoogleSpeechEngine(
        SpeechSecrets secrets,
        HttpClient? http = null,
        Func<TimeSpan, CancellationToken, Task>? wait = null,
        Func<DateTimeOffset>? now = null)
        : base(Service, CloudEngines.Google, secrets, http, wait)
    {
        _now = now ?? (() => DateTimeOffset.UtcNow);
    }

    /// <inheritdoc />
    public override Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        var inputs = Chunks(text.Trim(), voice.Voice).Select(chunk => new JsonObject { ["text"] = chunk });

        return SpeakChunksAsync(inputs, voice, language, outputPath, risky: null, cancellationToken);
    }

    /// <summary>Says each input in turn, in one sign-in, and writes the MP3s joined.</summary>
    private async Task SpeakChunksAsync(
        IEnumerable<JsonObject> inputs,
        VoiceChoice voice,
        Language language,
        string outputPath,
        IReadOnlyList<string>? risky,
        CancellationToken cancellationToken)
    {
        var sign = await SignInAsync(cancellationToken);
        using var audio = new MemoryStream();

        foreach (var input in inputs)
            audio.Write((await SynthesizeAsync(input, voice, language, sign, risky, timed: false, cancellationToken)).Audio);

        await WriteAudioAsync(audio.ToArray(), outputPath, voice.Voice, cancellationToken);
    }

    /// <summary>
    /// What Google does beyond text, by its SSML documentation: <c>sub</c>, <c>phoneme</c>,
    /// <c>say-as</c> (spelling, dates, numbers) and <c>break</c> for every voice. <c>lang</c> and
    /// <c>emphasis</c> too, except for Chirp 3 HD voices, whose SSML (in preview) lists neither and
    /// ignores what it does not list.
    /// </summary>
    public override SpeechCapabilities CapabilitiesFor(VoiceChoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);

        var chirp = voice.Voice.Contains("Chirp", StringComparison.OrdinalIgnoreCase);

        return new SpeechCapabilities(
            Alias: true, Phonemes: true, Spell: true, Language: !chirp, SayAs: true, Pause: true, Emphasis: !chirp);
    }

    /// <inheritdoc />
    public override string Preview(SpokenLine line, VoiceChoice voice, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(voice);

        return line.IsText ? line.PlainText.Trim() : string.Join(Environment.NewLine, SsmlChunks(line, voice.Voice));
    }

    /// <inheritdoc />
    public override async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.WordTimings && Marked(request.Line) is { } marked)
        {
            try
            {
                return await SpeakTimedAsync(request, marked, cancellationToken);
            }
            catch (MarksRefusedException)
            {
                // A voice that takes no marks, or the beta that refuses it: the paragraph is said
                // without marks, and its words are estimated.
            }
        }

        // Text alone is sent as text; anything the lexicon or a bracket added goes as SSML.
        if (request.Line.IsText)
        {
            await SpeakAsync(request.Line.PlainText, request.Voice, request.Language, request.OutputPath, cancellationToken);

            return SpeechResult.Nothing;
        }

        var inputs = SsmlChunks(request.Line, request.Voice.Voice).Select(ssml => new JsonObject { ["ssml"] = ssml });

        await SpeakChunksAsync(inputs, request.Voice, request.Language, request.OutputPath, request.Line.Risky, cancellationToken);

        return SpeechResult.Nothing;
    }

    /// <summary>
    /// The paragraph said with a <c>&lt;mark&gt;</c> before every word, through <c>v1beta1</c> with
    /// <c>enableTimePointing: ["SSML_MARK"]</c>, which answers with the audio and when each mark was
    /// reached (<c>timepoints[].markName</c>, <c>timepoints[].timeSeconds</c>) —
    /// https://cloud.google.com/text-to-speech/docs/reference/rest/v1beta1/text/synthesize.
    /// The same voice, rate and audio as <c>v1</c>; only the answer has more in it.
    /// </summary>
    private async Task<SpeechResult> SpeakTimedAsync(SpeechRequest request, MarkedSsml marked, CancellationToken cancellationToken)
    {
        var sign = await SignInAsync(cancellationToken);

        var (audio, timepoints) = await SynthesizeAsync(
            new JsonObject { ["ssml"] = marked.Ssml }, request.Voice, request.Language, sign, request.Line.Risky, timed: true, cancellationToken);

        await WriteAudioAsync(audio, request.OutputPath, request.Voice.Voice, cancellationToken);

        return new SpeechResult(Words(marked.Words, timepoints));
    }

    /// <summary>
    /// One request to <c>text:synthesize</c>: through <c>v1</c>, or through <c>v1beta1</c> asking for
    /// the marks' timepoints when <paramref name="timed"/>.
    /// </summary>
    private async Task<(byte[] Audio, IReadOnlyList<(string Mark, double Seconds)> Timepoints)> SynthesizeAsync(
        JsonObject input,
        VoiceChoice voice,
        Language language,
        Func<HttpRequestMessage, HttpRequestMessage> sign,
        IReadOnlyList<string>? risky,
        bool timed,
        CancellationToken cancellationToken)
    {
        var audio = new JsonObject { ["audioEncoding"] = "MP3" };

        if (voice.Rate is { } rate)
            audio["speakingRate"] = Math.Round(SpeechRate.Multiplier(rate), 3);

        var body = new JsonObject
        {
            ["input"] = input,
            ["voice"] = new JsonObject { ["languageCode"] = VoiceInfo.LocaleOf(voice.Voice, language), ["name"] = voice.Voice },
            ["audioConfig"] = audio,
        };

        if (timed)
            body["enableTimePointing"] = new JsonArray("SSML_MARK");

        var json = body.ToJsonString();
        var api = timed ? BetaApi : Api;

        using var response = await SendAsync(
            () =>
            {
                var request = sign(new HttpRequestMessage(HttpMethod.Post, $"{api}/text:synthesize"));

                request.Content = CloudHttp.Json(json);

                return request;
            },
            cancellationToken);

        await ThrowIfSsmlRejectedAsync(response, voice.Voice, risky, cancellationToken);

        // Refused only because of the marks or the beta (a voice whose SSML takes no <mark>): said
        // again the ordinary way by the caller. A key refused with 400 is refused there too, and explained.
        if (timed && response.StatusCode == HttpStatusCode.BadRequest)
            throw new MarksRefusedException();

        await Check(response, $"voice '{voice.Voice}'", cancellationToken);

        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

            var content = document.RootElement.TryGetProperty("audioContent", out var value) ? value.GetString() : null;

            return (string.IsNullOrEmpty(content) ? [] : Convert.FromBase64String(content), Timepoints(document.RootElement));
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            throw new RenderException($"{Service} answered for voice '{voice.Voice}' with something that is not audio.", ex);
        }
    }

    /// <summary>
    /// The <c>timepoints</c> of an answer — each <c>markName</c> with its <c>timeSeconds</c> — or none.
    /// https://cloud.google.com/text-to-speech/docs/reference/rest/v1beta1/text/synthesize#timepoint
    /// </summary>
    internal static IReadOnlyList<(string Mark, double Seconds)> Timepoints(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("timepoints", out var list)
            || list.ValueKind != JsonValueKind.Array)
            return [];

        var found = new List<(string, double)>();

        foreach (var point in list.EnumerateArray())
        {
            if (point.ValueKind == JsonValueKind.Object
                && point.TryGetProperty("markName", out var name) && name.ValueKind == JsonValueKind.String
                && point.TryGetProperty("timeSeconds", out var seconds) && seconds.ValueKind == JsonValueKind.Number)
                found.Add((name.GetString()!, seconds.GetDouble()));
        }

        return found;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        var sign = await SignInAsync(cancellationToken);
        var url = string.IsNullOrWhiteSpace(language) ? $"{Api}/voices" : $"{Api}/voices?languageCode={Uri.EscapeDataString(language.Trim())}";

        using var response = await SendAsync(
            () => sign(new HttpRequestMessage(HttpMethod.Get, url)), cancellationToken);

        await Check(response, "the list of voices", cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        var voices = new List<VoiceInfo>();

        if (!document.RootElement.TryGetProperty("voices", out var list) || list.ValueKind != JsonValueKind.Array)
            return voices;

        foreach (var voice in list.EnumerateArray())
        {
            var languages = voice.TryGetProperty("languageCodes", out var codes) && codes.ValueKind == JsonValueKind.Array
                ? codes.EnumerateArray().Select(c => c.GetString() ?? string.Empty).ToList()
                : [];

            if (!languages.Any(l => VoiceInfo.SameLanguage(l, language)))
                continue;

            var name = JsonFields.Text(voice, "name");

            voices.Add(new VoiceInfo(name, string.Join(", ", languages), VoiceInfo.Describe(JsonFields.Text(voice, "ssmlGender"), Kind(name))));
        }

        return voices;
    }

    /// <summary>What kind of voice a name is, which is also what it costs — see the table in docs/narration.md.</summary>
    private static string? Kind(string name)
        => name.Contains("Chirp3-HD", StringComparison.Ordinal) ? "Chirp 3 HD"
            : name.Contains("Neural2", StringComparison.Ordinal) ? "Neural2"
            : name.Contains("Wavenet", StringComparison.Ordinal) ? "WaveNet"
            : name.Contains("Studio", StringComparison.Ordinal) ? "Studio"
            : name.Contains("Standard", StringComparison.Ordinal) ? "Standard"
            : null;

    private Task Check(HttpResponseMessage response, string what, CancellationToken cancellationToken)
        => ThrowIfFailedAsync(response, what, (status, detail) =>
        {
            // Google answers a wrong key with 400 and says so in the message, not with 401.
            var refused = status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                || detail.Contains("API key not valid", StringComparison.OrdinalIgnoreCase)
                || detail.Contains("API_KEY_INVALID", StringComparison.Ordinal);

            return refused
                ? $"{Service} refused the request for {what} (HTTP {(int)status}). Check {Secret.GoogleKey.Name} (or " +
                  $"{Secret.GoogleCredentials.Name}), that the Cloud Text-to-Speech API is enabled in the key's project, " +
                  $"that billing is on, and that the key is allowed to call it.{detail}"
                : status == HttpStatusCode.BadRequest
                    ? $"{Service} did not accept the request for {what} (HTTP 400); its own words say why.{detail} " +
                      "If it is about the voice, 'cueline voices --engine google --lang <code>' lists the names it takes."
                    : null;
        }, cancellationToken);
}
