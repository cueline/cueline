using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>What the ElevenLabs engine and its pronunciation dictionaries share about the service.</summary>
internal static class ElevenLabsApi
{
    /// <summary>The service's name in messages.</summary>
    public const string Service = "ElevenLabs";

    /// <summary>Where every endpoint starts.</summary>
    public const string Root = "https://api.elevenlabs.io";

    /// <summary>How many pages of a list are read at most, so a broken answer cannot loop for ever.</summary>
    private const int MostPages = 20;

    /// <summary>A request with the key in <c>xi-api-key</c>.</summary>
    public static HttpRequestMessage Request(HttpMethod method, string url, string key)
    {
        var request = new HttpRequestMessage(method, url);

        request.Headers.Add("xi-api-key", key);

        return request;
    }

    /// <summary>
    /// Every page of a list: <paramref name="url"/>, then again with <paramref name="cursorQuery"/> set to the
    /// answer's <paramref name="cursorField"/> while it says <c>has_more</c>. Each page's root is valid until the next.
    /// </summary>
    public static async IAsyncEnumerable<JsonElement> PagesAsync(
        Func<string, Task<HttpResponseMessage>> get,
        string url,
        string cursorQuery,
        string cursorField,
        Func<HttpResponseMessage, Task> check,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string? cursor = null;

        for (var page = 0; page < MostPages; page++)
        {
            using var response = await get(cursor is null ? url : $"{url}&{cursorQuery}={Uri.EscapeDataString(cursor)}");

            await check(response);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = document.RootElement;

            yield return root;

            cursor = root.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True
                ? JsonFields.Text(root, cursorField)
                : null;

            if (string.IsNullOrEmpty(cursor))
                yield break;
        }
    }
}
