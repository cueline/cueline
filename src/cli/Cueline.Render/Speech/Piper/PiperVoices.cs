using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>
/// The voices Piper has, read from the index its own downloader reads. Needs no key.
/// <para>
/// Piper does not download a voice by itself: <c>cueline install piper --voice en_US-ljspeech-high</c>
/// fetches one, checked, into the folder the built-in engine reads. This only says which names exist.
/// </para>
/// </summary>
internal sealed class PiperVoices(HttpClient? http = null) : IVoiceCatalog
{
    /// <summary>The voice repository on Hugging Face.</summary>
    public const string Repository = "https://huggingface.co/rhasspy/piper-voices";

    /// <summary>
    /// The revision of the voice repository the voice list is read at and the pinned voices were checked
    /// at: one fixed revision, never a branch that moves under a release.
    /// </summary>
    public const string Revision = "e7229f7d33a10e145e109b886d661984201ac3c4";

    /// <summary>Where the index of every Piper voice is published, at <see cref="Revision"/>.</summary>
    public const string Index = $"{Repository}/resolve/{Revision}/voices.json";

    // The index is a public file its host serves by redirecting, and the request carries no key and no text.
    private static readonly HttpClient Following = new() { Timeout = TimeSpan.FromSeconds(100) };

    private readonly HttpClient _http = http ?? Following;

    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        using var response = await CloudHttp.SendAsync(
            _http, () => new HttpRequestMessage(HttpMethod.Get, Index), "The Piper voice index", CloudHttp.Wait, cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new RenderException(
                $"The Piper voice index ({Index}) could not be read (HTTP {(int)response.StatusCode}).");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        var voices = new List<VoiceInfo>();

        foreach (var entry in document.RootElement.EnumerateObject())
        {
            var voice = entry.Value;
            var code = voice.TryGetProperty("language", out var lang) && lang.TryGetProperty("code", out var c) ? c.GetString() ?? string.Empty : string.Empty;

            if (!VoiceInfo.SameLanguage(code, language))
                continue;

            var english = lang.ValueKind == JsonValueKind.Object && lang.TryGetProperty("name_english", out var n) ? n.GetString() : null;
            var country = lang.ValueKind == JsonValueKind.Object && lang.TryGetProperty("country_english", out var k) ? k.GetString() : null;
            var quality = voice.TryGetProperty("quality", out var q) ? q.GetString() : null;

            voices.Add(new VoiceInfo(
                entry.Name,
                code,
                string.Join(" · ", new[] { english is null ? null : $"{english} ({country})", quality }.OfType<string>())));
        }

        return [.. voices.OrderBy(v => v.Id, StringComparer.Ordinal)];
    }
}
