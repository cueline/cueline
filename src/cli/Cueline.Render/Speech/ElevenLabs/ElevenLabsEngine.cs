using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// ElevenLabs, called over its REST API: <c>"engine": "elevenlabs"</c>.
/// <para>
/// The voice is a voice id (<c>21m00Tcm4TlvDq8ikWAM</c>) or the name a voice has in the account's
/// "My Voices" (<c>Rachel</c>); a name is looked up once per run. The model is
/// <see cref="DefaultModel"/> unless the voice says <c>"model"</c>. Needs
/// <see cref="Secret.ElevenLabsKey"/>, looked for only when something has to be said.
/// </para>
/// </summary>
internal sealed partial class ElevenLabsEngine : CloudSpeechEngine, IVoiceCatalog
{
    private const string Service = ElevenLabsApi.Service;

    /// <summary>
    /// The model used when a voice names none: ElevenLabs' own default, which reads 29 languages and
    /// is the steadiest over long passages — which is what narration is.
    /// </summary>
    public const string DefaultModel = "eleven_multilingual_v2";

    /// <summary>MP3 at 44.1 kHz, 128 kbit/s: the default, and the best MP3 every plan may ask for.</summary>
    public const string OutputFormat = "mp3_44100_128";

    /// <summary>The only model that reads phonemes, by ElevenLabs' documentation.</summary>
    private const string PhonemeModel = "eleven_flash_v2";

    private readonly Dictionary<string, string> _ids = new(StringComparer.OrdinalIgnoreCase);
    private readonly ElevenLabsDictionaries? _dictionaries;

    /// <summary>The engine, attaching <paramref name="dictionaries"/> — the project's lexicon on the account — to every request when given.</summary>
    public ElevenLabsEngine(
        SpeechSecrets secrets,
        HttpClient? http = null,
        Func<TimeSpan, CancellationToken, Task>? wait = null,
        ElevenLabsDictionaries? dictionaries = null)
        : base(Service, CloudEngines.ElevenLabs, secrets, http, wait)
    {
        _dictionaries = dictionaries;
    }

    /// <inheritdoc />
    public override Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
        => SpeakAsync(text, voice, language, outputPath, timings: false, cancellationToken);

    /// <summary>
    /// What ElevenLabs does beyond text, by its documentation: <c>&lt;break time&gt;</c> in the text,
    /// except on Eleven v3 and v4, which "do not support SSML break tags"; and
    /// <c>&lt;phoneme&gt;</c> for single words, "only compatible with the eleven_flash_v2 model".
    /// Everything else — an alias, a spelled word — is the text replaced before it is sent, which is
    /// what a pronunciation dictionary's alias rule would do, and does inflected forms besides.
    /// </summary>
    public override SpeechCapabilities CapabilitiesFor(VoiceChoice voice)
    {
        ArgumentNullException.ThrowIfNull(voice);

        var model = Model(voice);

        return new SpeechCapabilities(
            Phonemes: model == PhonemeModel,
            PhonemesSingleWordOnly: true,
            Pause: !NoBreaks(model),
            MaxPauseMs: 3000);
    }

    /// <summary>The models that read no break tags: Eleven v3 and v4.</summary>
    internal static bool NoBreaks(string model) => model.Contains("_v3", StringComparison.Ordinal) || model.Contains("_v4", StringComparison.Ordinal);

    private static string Model(VoiceChoice voice) => voice.Model ?? DefaultModel;

    /// <inheritdoc />
    public override string Preview(SpokenLine line, VoiceChoice voice, Language language) => Text(line).Trim();

    /// <inheritdoc />
    public override async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var words = await SpeakAsync(Text(request.Line), request.Voice, request.Language, request.OutputPath, request.WordTimings, cancellationToken);

        return new SpeechResult(words);
    }

    /// <summary>
    /// The text ElevenLabs is sent for a paragraph: the text itself, with a <c>&lt;break&gt;</c> for a
    /// pause and a <c>&lt;phoneme&gt;</c> for a word said by its sounds — the tags it reads inside text,
    /// the phoneme written as XML like Azure's and Google's, so an <c>&amp;</c> or <c>&lt;</c> in the word stays a character.
    /// </summary>
    internal static string Text(SpokenLine line)
        => line.IsText
            ? line.PlainText
            : string.Concat(line.Nodes.Select(node => node switch
            {
                PauseNode pause => string.Create(CultureInfo.InvariantCulture, $"<break time=\"{pause.Ms / 1000.0:0.0##}s\" />"),
                PhonemeNode phoneme => SsmlNodes.Phoneme(phoneme, XNamespace.None).ToString(SaveOptions.DisableFormatting),
                _ => node.Plain,
            }));

    private async Task<IReadOnlyList<VoiceWord>?> SpeakAsync(
        string text, VoiceChoice voice, Language language, string outputPath, bool timings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        var key = Secrets.Require(Secret.ElevenLabsKey, "<api-key>");
        var model = Model(voice);

        var body = new JsonObject
        {
            ["text"] = text.Trim(),
            ["model_id"] = model,
        };

        if (LanguageCode(model, language) is { } code)
            body["language_code"] = code;

        if (voice.Rate is { } rate)
            body["voice_settings"] = new JsonObject { ["speed"] = Math.Round(SpeechRate.Multiplier(rate), 3) };

        // The lexicon kept on the account. It does not change the cache key: what Cueline replaced is
        // already in the text, and the key is that text.
        if (_dictionaries is not null
            && await _dictionaries.EnsureAsync(key, language, phonemes: model == PhonemeModel, cancellationToken) is { } locator)
        {
            body["pronunciation_dictionary_locators"] = new JsonArray(
                new JsonObject { ["pronunciation_dictionary_id"] = locator.Id, ["version_id"] = locator.VersionId });
        }

        var json = body.ToJsonString();
        var id = await IdAsync(voice.Voice, key, cancellationToken);

        var response = await SynthesizeAsync(id, json, key, timings, cancellationToken);

        // Twenty letters and digits look like an id, and are also a perfectly good name for a voice.
        // Asked as an id and not found, it is asked for once more as a name before giving up.
        if (response.StatusCode == HttpStatusCode.NotFound && id == voice.Voice && !_ids.ContainsKey(voice.Voice))
        {
            response.Dispose();

            id = await NameAsync(voice.Voice, key, cancellationToken);
            response = await SynthesizeAsync(id, json, key, timings, cancellationToken);
        }

        using (response)
        {
            await Check(response, $"voice '{voice.Voice}'", cancellationToken);

            if (!timings)
            {
                await WriteAudioAsync(await response.Content.ReadAsByteArrayAsync(cancellationToken), outputPath, voice.Voice, cancellationToken);

                return null;
            }

            var (audio, words) = Timed(await response.Content.ReadAsStringAsync(cancellationToken), voice.Voice);

            await WriteAudioAsync(audio, outputPath, voice.Voice, cancellationToken);

            return words;
        }
    }

    /// <summary>
    /// The models that can be told which language to read — the v2.5 Flash and Turbo models, by
    /// ElevenLabs' documentation; the others refuse a <c>language_code</c> with an error, so they are
    /// never sent one. Told, a short sentence such as a product name is not read in the wrong accent.
    /// </summary>
    internal static string? LanguageCode(string model, Language language)
        => model.Contains("_v2_5", StringComparison.Ordinal) ? language.Primary : null;

    private Task<HttpResponseMessage> SynthesizeAsync(string id, string json, string key, bool timings, CancellationToken cancellationToken)
        => SendAsync(
            () =>
            {
                var path = timings ? "/with-timestamps" : string.Empty;
                var request = ElevenLabsApi.Request(HttpMethod.Post, $"{ElevenLabsApi.Root}/v1/text-to-speech/{Uri.EscapeDataString(id)}{path}?output_format={OutputFormat}", key);

                request.Content = CloudHttp.Json(json);

                return request;
            },
            cancellationToken);

    private Task Check(HttpResponseMessage response, string what, CancellationToken cancellationToken)
        => ThrowIfFailedAsync(response, what, (status, detail) => status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.PaymentRequired =>
                $"{Service} refused the request for {what} (HTTP {(int)status}): the key is wrong, limited to other " +
                $"endpoints, or the month's credits are used up. Check {Secret.ElevenLabsKey.Name}.{detail}",
            HttpStatusCode.NotFound =>
                $"{Service} does not know {what} (HTTP 404). 'cueline voices --engine elevenlabs' lists the voices this " +
                $"key can use.{detail}",
            HttpStatusCode.TooManyRequests =>
                $"{Service} is still refusing requests {CloudHttp.GaveUp} (HTTP 429). Wait and run again — " +
                $"what was said so far is cached.{detail}",
            _ => null,
        }, cancellationToken);
}
