using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cueline.Render.Speech;

internal sealed partial class ElevenLabsEngine
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        var key = Secrets.Require(Secret.ElevenLabsKey, "<api-key>");
        var voices = new List<VoiceInfo>();

        foreach (var voice in await AllAsync(key, cancellationToken))
        {
            // Most voices read every language their model does, and say which they were made in only
            // in a label. A voice that names no language at all is shown for every language asked.
            if (voice.Languages.Count > 0 && !voice.Languages.Any(l => VoiceInfo.SameLanguage(l, language)))
                continue;

            voices.Add(new VoiceInfo(
                voice.Id,
                voice.Languages.Count > 0 ? string.Join(", ", voice.Languages) : "any",
                VoiceInfo.Describe(voice.Name, voice.Category, voice.Description)));
        }

        return voices;
    }

    /// <summary>
    /// The id for a voice the project named — the id itself, or the id of the voice with that name.
    /// Names are matched whole, ignoring case, and also by the part before " - ", which is how
    /// ElevenLabs writes its descriptive names ("Rachel - calm narrator").
    /// </summary>
    private async Task<string> IdAsync(string voice, string key, CancellationToken cancellationToken)
    {
        if (_ids.TryGetValue(voice, out var known))
            return known;

        return IdPattern().IsMatch(voice) ? voice : await NameAsync(voice, key, cancellationToken);
    }

    /// <summary>The id of the voice with this name in the account, remembered for the rest of the run.</summary>
    private async Task<string> NameAsync(string voice, string key, CancellationToken cancellationToken)
    {
        var all = await AllAsync(key, cancellationToken);

        var found = all.FirstOrDefault(v => v.Name.Equals(voice, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(v => v.Name.Split(" - ", 2)[0].Trim().Equals(voice, StringComparison.OrdinalIgnoreCase))
            ?? throw new RenderException(
                $"ElevenLabs has no voice called '{voice}' in this account. Its voices: " +
                $"{(all.Count == 0 ? "none" : string.Join(", ", all.Take(20).Select(v => v.Name)))}. Use a voice id, or add " +
                "the voice to \"My Voices\" first — the free plan cannot use library voices over the API. " +
                "'cueline voices --engine elevenlabs' lists ids and names.");

        _ids[voice] = found.Id;

        return found.Id;
    }

    private async Task<List<Found>> AllAsync(string key, CancellationToken cancellationToken)
    {
        var all = new List<Found>();

        await foreach (var page in ElevenLabsApi.PagesAsync(
            url => SendAsync(() => ElevenLabsApi.Request(HttpMethod.Get, url, key), cancellationToken),
            $"{ElevenLabsApi.Root}/v2/voices?page_size=100",
            "next_page_token",
            "next_page_token",
            response => Check(response, "the list of voices", cancellationToken),
            cancellationToken))
        {
            if (page.TryGetProperty("voices", out var voices) && voices.ValueKind == JsonValueKind.Array)
                all.AddRange(voices.EnumerateArray().Select(Read));
        }

        return all;
    }

    private static Found Read(JsonElement voice)
    {
        var languages = new List<string>();

        if (voice.TryGetProperty("verified_languages", out var verified) && verified.ValueKind == JsonValueKind.Array)
        {
            foreach (var language in verified.EnumerateArray())
            {
                if (JsonFields.Text(language, "locale") is { Length: > 0 } locale)
                    languages.Add(locale);
                else if (JsonFields.Text(language, "language") is { Length: > 0 } code)
                    languages.Add(code);
            }
        }

        string? description = null;

        if (voice.TryGetProperty("labels", out var labels) && labels.ValueKind == JsonValueKind.Object)
        {
            if (languages.Count == 0 && JsonFields.Text(labels, "language") is { Length: > 0 } labelled)
                languages.Add(labelled);

            description = string.Join(", ", labels.EnumerateObject()
                .Where(l => l.Name != "language" && l.Value.ValueKind == JsonValueKind.String)
                .Select(l => l.Value.GetString()));
        }

        return new Found(
            JsonFields.Text(voice, "voice_id"),
            JsonFields.Text(voice, "name"),
            JsonFields.Text(voice, "category"),
            description,
            [.. languages.Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    /// <summary>A voice id: twenty letters and digits, no spaces.</summary>
    [GeneratedRegex("^[A-Za-z0-9]{20}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    private sealed record Found(string Id, string Name, string Category, string? Description, IReadOnlyList<string> Languages);
}
