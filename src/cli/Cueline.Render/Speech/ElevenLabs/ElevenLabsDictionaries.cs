using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>
/// The project's lexicon as a pronunciation dictionary on the ElevenLabs account, attached to every
/// request — one dictionary per project and language, named <c>cueline-&lt;project&gt;-&lt;language&gt;</c>.
/// <para>
/// <b>Kept, not remade.</b> What was last sent — the rules' hash, the dictionary's id and its version —
/// is kept in <c>elevenlabs-dictionaries.json</c> in the project's cache. The same lexicon is the same
/// version, and a render adds nothing to the account; a changed lexicon is one new version
/// (<c>set-rules</c>). With nothing kept (a new machine, a cleared cache), the dictionary is looked up
/// by its name before one is made, so an account does not fill with copies.
/// </para>
/// <para>
/// <b>Alongside the text Cueline replaces, not instead of it.</b> A dictionary matches whole words and
/// cannot inflect: <c>Zorbicu</c> is not <c>Zorbic</c>. Each rule matches case as the lexicon does —
/// <c>case_sensitive</c> is false unless the entry is spelled or has <c>matchCase</c>, or another rule writes
/// the same word in another case. Cueline replaces the words
/// itself before sending, endings included; the dictionary carries the same entries for whatever
/// reaches the service as written. Phoneme rules go only into the dictionary of a model that reads
/// phonemes (<c>eleven_flash_v2</c>), named with <c>-phonemes</c> after the language.
/// </para>
/// <para>
/// API, by ElevenLabs' reference: <c>POST /v1/pronunciation-dictionaries/add-from-rules</c>
/// (<c>name</c>, <c>rules</c>; answers <c>id</c>, <c>version_id</c>),
/// <c>POST /v1/pronunciation-dictionaries/{id}/set-rules</c> (replaces every rule; answers
/// <c>id</c>, <c>version_id</c>), <c>GET /v1/pronunciation-dictionaries</c> (<c>pronunciation_dictionaries</c>
/// with <c>id</c>, <c>name</c>, <c>latest_version_id</c>; <c>has_more</c>, <c>next_cursor</c>). A request
/// takes at most three dictionaries in <c>pronunciation_dictionary_locators</c>; Cueline sends one.
/// </para>
/// </summary>
internal sealed partial class ElevenLabsDictionaries
{
    private const string Service = ElevenLabsApi.Service;
    private const string Api = ElevenLabsApi.Root;

    /// <summary>How many times making a dictionary is tried, looking on the account between tries.</summary>
    private const int CreateAttempts = 3;

    /// <summary>Name of the file in the project's cache that remembers what was sent.</summary>
    public const string StateFileName = "elevenlabs-dictionaries.json";

    private readonly Lexicon _lexicon;
    private readonly string _project;
    private readonly string _stateFile;
    private readonly HttpClient _http;
    private readonly Func<TimeSpan, CancellationToken, Task> _wait;
    private readonly Dictionary<string, Locator?> _known = new(StringComparer.Ordinal);

    /// <inheritdoc cref="ElevenLabsDictionaries"/>
    /// <param name="lexicon">The project's lexicon.</param>
    /// <param name="project">The project's name, as the dictionaries are named.</param>
    /// <param name="cacheFolder">The project's cache, where what was sent is remembered.</param>
    /// <param name="http">How to reach the service.</param>
    /// <param name="wait">How to wait between attempts.</param>
    public ElevenLabsDictionaries(
        Lexicon lexicon, string project, string cacheFolder, HttpClient? http = null, Func<TimeSpan, CancellationToken, Task>? wait = null)
    {
        _lexicon = lexicon ?? throw new ArgumentNullException(nameof(lexicon));
        ArgumentException.ThrowIfNullOrWhiteSpace(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheFolder);

        _project = Slug(project);
        _stateFile = Path.Combine(cacheFolder, StateFileName);
        _http = http ?? CloudHttp.Shared;
        _wait = wait ?? CloudHttp.Wait;
    }

    /// <summary>The name of the dictionary for a language, and for a model that reads phonemes or not.</summary>
    public string NameFor(Language language, bool phonemes)
        => $"cueline-{_project}-{Slug(language)}{(phonemes ? "-phonemes" : string.Empty)}";

    /// <summary>
    /// The rules for a language: an alias for each word or form with <c>say</c>, its letters
    /// for a spelled word, and — only where the model reads them — a phoneme for a single word, or form, with
    /// <c>ipa</c> and no <c>say</c>. A foreign phrase (<c>lang</c>) has no rule a dictionary can hold.
    /// A rule for a word found in any case says <c>"case_sensitive": false</c>; one that matches case,
    /// or whose word another rule writes in another case, leaves it at the service's default, true.
    /// </summary>
    public JsonArray Rules(Language language, bool phonemes)
    {
        var rules = new JsonArray();

        foreach (var (written, entry) in _lexicon.Entries(language))
        {
            if (entry.Spell)
                rules.Add(Cased(Alias(written, TermPart.Spelled(written)), entry));
            else if (Rule(written, entry, phonemes) is { } rule)
                rules.Add(Cased(rule, entry));

            // A form is a headword of its own, so it gets the rule an entry with its say and ipa would.
            foreach (var (form, said) in (entry.Forms ?? []).OrderBy(f => f.Key, StringComparer.Ordinal))
                if (Rule(form, said.ToEntry(entry), phonemes) is { } formRule)
                    rules.Add(Cased(formRule, entry));
        }

        // Two rules for one word in different cases (Vexo and vexo) would both find VEXO, and the service
        // would choose. Each then matches only as written — the one the render, too, takes first.
        foreach (var rule in rules.GroupBy(r => r!["string_to_replace"]!.GetValue<string>(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).SelectMany(g => g))
            rule!.AsObject().Remove("case_sensitive");

        return rules;
    }

    /// <summary>
    /// The dictionary to attach for a language — made, brought up to date or found as needed — or
    /// <c>null</c> when the lexicon has nothing for it to hold.
    /// </summary>
    public async Task<Locator?> EnsureAsync(string key, Language language, bool phonemes, CancellationToken cancellationToken)
    {
        var name = NameFor(language, phonemes);

        if (_known.TryGetValue(name, out var already))
            return already;

        var rules = Rules(language, phonemes);

        if (rules.Count == 0)
            return _known[name] = null;

        var hash = Hash(rules.ToJsonString());
        var state = Load();

        if (state.TryGetValue(name, out var kept) && kept.Hash == hash)
            return _known[name] = kept.Locator;

        var id = kept?.Locator.Id ?? await FindAsync(name, key, cancellationToken);

        var locator = id is null
            ? await CreateAsync(name, rules, key, cancellationToken)
            : await SetRulesAsync(id, rules, key, name, cancellationToken);

        state[name] = new Kept(hash, locator);
        Save(state);

        return _known[name] = locator;
    }

    private async Task<string?> FindAsync(string name, string key, CancellationToken cancellationToken)
    {
        await foreach (var page in ElevenLabsApi.PagesAsync(
            url => CloudHttp.SendAsync(_http, () => ElevenLabsApi.Request(HttpMethod.Get, url, key), Service, _wait, cancellationToken),
            $"{Api}/v1/pronunciation-dictionaries?page_size=100",
            "cursor",
            "next_cursor",
            response => Check(response, name, cancellationToken),
            cancellationToken))
        {
            if (!page.TryGetProperty("pronunciation_dictionaries", out var list) || list.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var dictionary in list.EnumerateArray())
            {
                if (JsonFields.Text(dictionary, "name") == name && JsonFields.Text(dictionary, "id") is { Length: > 0 } id)
                    return id;
            }
        }

        return null;
    }

    /// <summary>
    /// Makes the dictionary. Every <c>add-from-rules</c> that gets through makes one more dictionary on
    /// the account, so it is never simply sent again: after an answer that does not prove it was not
    /// done (a server error, a connection lost after sending) the account is searched for the name
    /// first, and a dictionary found there is brought up to date instead of made a second time.
    /// </summary>
    private async Task<Locator> CreateAsync(string name, JsonArray rules, string key, CancellationToken cancellationToken)
    {
        var json = new JsonObject { ["name"] = name, ["rules"] = rules.DeepClone() }.ToJsonString();

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await CloudHttp.SendNonIdempotentAsync(
                    _http, () => Post($"{Api}/v1/pronunciation-dictionaries/add-from-rules", json, key), Service, _wait, cancellationToken);

                if ((int)response.StatusCode < 500 || attempt >= CreateAttempts)
                    return await LocatorAsync(response, name, cancellationToken);
            }
            catch (UnconfirmedRequestException) when (attempt < CreateAttempts)
            {
                // Looked for below.
            }

            await _wait(CloudHttp.Backoff(attempt), cancellationToken);

            if (await FindAsync(name, key, cancellationToken) is { } made)
                return await SetRulesAsync(made, rules, key, name, cancellationToken);
        }
    }

    /// <summary>Gives a dictionary the rules; sending the same rules again only adds a version.</summary>
    private async Task<Locator> SetRulesAsync(string id, JsonArray rules, string key, string name, CancellationToken cancellationToken)
    {
        var json = new JsonObject { ["rules"] = rules.DeepClone() }.ToJsonString();

        using var response = await CloudHttp.SendAsync(
            _http, () => Post($"{Api}/v1/pronunciation-dictionaries/{Uri.EscapeDataString(id)}/set-rules", json, key), Service, _wait, cancellationToken);

        return await LocatorAsync(response, name, cancellationToken);
    }

    private static HttpRequestMessage Post(string url, string json, string key)
    {
        var request = ElevenLabsApi.Request(HttpMethod.Post, url, key);

        request.Content = CloudHttp.Json(json);

        return request;
    }

    private static async Task<Locator> LocatorAsync(HttpResponseMessage response, string name, CancellationToken cancellationToken)
    {
        await Check(response, name, cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        var id = JsonFields.Text(document.RootElement, "id");
        var version = JsonFields.Text(document.RootElement, "version_id");

        return id is { Length: > 0 } && version is { Length: > 0 }
            ? new Locator(id, version)
            : throw new RenderException($"{Service} made the pronunciation dictionary '{name}' but did not say its id and version.");
    }

    private static async Task Check(HttpResponseMessage response, string name, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var hint = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? $" The key may be limited to Text to Speech; allow it Pronunciation Dictionaries too, or turn this off with \"elevenlabs\": {{ \"dictionary\": false }} in cueline.json."
            : string.Empty;

        throw new RenderException(
            $"{Service} failed (HTTP {(int)response.StatusCode}) with the pronunciation dictionary '{name}'.{hint}" +
            await CloudHttp.DetailAsync(response, cancellationToken));
    }

    private Dictionary<string, Kept> Load()
    {
        try
        {
            return File.Exists(_stateFile)
                ? JsonSerializer.Deserialize<Dictionary<string, Kept>>(File.ReadAllText(_stateFile), Format) ?? []
                : [];
        }
        catch (JsonException)
        {
            // Unreadable is the same as nothing kept: the dictionary is found again by its name.
            return [];
        }
    }

    private void Save(Dictionary<string, Kept> state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_stateFile)!);
        File.WriteAllText(_stateFile, JsonSerializer.Serialize(state, Format));
    }

    /// <summary>The rule for a word or a form: an alias for its <c>say</c>, else a phoneme for its <c>ipa</c> where the model reads one, a single word at a time.</summary>
    private static JsonObject? Rule(string written, LexiconEntry entry, bool phonemes)
        => entry.Say is { } say ? Alias(written, say)
            : entry.Ipa is { } ipa && phonemes && !written.Any(char.IsWhiteSpace)
                ? new JsonObject { ["type"] = "phoneme", ["string_to_replace"] = written, ["phoneme"] = ipa, ["alphabet"] = "ipa" }
                : null;

    private static JsonObject Alias(string written, string say)
        => new() { ["type"] = "alias", ["string_to_replace"] = written, ["alias"] = say };

    /// <summary>A rule that finds its word in any case, unless the entry matches case.</summary>
    private static JsonObject Cased(JsonObject rule, LexiconEntry entry)
    {
        if (!entry.MatchesCase)
            rule["case_sensitive"] = false;

        return rule;
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static string Slug(string text)
    {
        var slug = Unsafe().Replace(text.Trim().ToLowerInvariant(), "-").Trim('-');

        return slug.Length == 0 ? "project" : slug;
    }

    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Unsafe();

    /// <summary>Which dictionary, and which of its versions, a request uses.</summary>
    public sealed record Locator(string Id, string VersionId);

    private sealed record Kept(string Hash, Locator Locator);
}
