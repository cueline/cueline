using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>
/// Cueline Voice, the text-to-speech program on this computer: <c>"engine": "cueline-voice"</c>.
/// <para>
/// Its port and token are new at every start, so <c>server.json</c> is read for every request. Another
/// program could have taken over the port, so the token is sent only after the server has proved that it
/// knows it.
/// </para>
/// </summary>
internal sealed class CuelineVoiceEngine : ISpeechEngine, IVoiceCatalog
{
    /// <summary>The variable that moves the program's data folder.</summary>
    public const string DataVariable = "CUELINE_VOICE_DATA";

    /// <summary>The file a running program writes into its data folder: its address and token.</summary>
    public const string ServerFile = "server.json";

    /// <summary>How the program is installed.</summary>
    public const string InstallIt = "cueline install cueline-voice";

    /// <summary>How the program is started.</summary>
    public const string StartIt = "double-click cueline-voice.cmd";

    /// <summary>Where the program is downloaded from.</summary>
    public const string Download = "https://github.com/cueline/cueline-voice/releases/latest";

    /// <summary>The most characters one request takes.</summary>
    public const int MaxCharacters = 4096;

    /// <summary>The only interface version of the program this engine speaks.</summary>
    private const string ApiVersion = "1";

    // Only speech takes long; whatever else may sit on the port must not hold a render for half an hour.
    private static readonly TimeSpan IdentityTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan VoicesTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SpeechTimeout = TimeSpan.FromMinutes(30);

    // How long one text waits for a busy program, and the waits its Retry-After is kept within.
    private static readonly TimeSpan BusyLimit = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ShortestWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(5);

    // The most of an answer that is read: /health comes from a program that has proved nothing yet, and an
    // endless answer must not fill the memory. Speech is some minutes of WAV at most.
    private const int IdentityBytes = 4 * 1024;
    private const int VoicesBytes = 1024 * 1024;
    private const int SpeechBytes = 256 * 1024 * 1024;

    // The random bytes of the challenge the program answers to prove it knows the token.
    private const int NonceBytes = 24;

    // How often and how long apart a busy revisions file is tried again.
    private const int RememberAttempts = 20;
    private static readonly TimeSpan RememberWait = TimeSpan.FromMilliseconds(10);

    private const string NotRunning = $"Cueline Voice is not running: {StartIt}, then run this again.";

    // No proxy and no redirects: the token and the narration go to this computer only.
    private static readonly HttpClient Shared =
        new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = SpeechTimeout };

    /// <summary>The file in the speech cache with each voice's last known revision; pruning leaves it.</summary>
    internal const string RevisionsFile = "cueline-voice.revisions.json";

    private readonly HttpClient _http;
    private readonly string? _dataFolder;
    private readonly string? _cacheFolder;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    // The server.json that could not be used, and why: a closed program leaves it behind, and asking it again
    // for every paragraph costs seconds each. A started program writes another one, which is asked.
    private Server? _unanswered;
    private string? _problem;
    private bool _noticed;

    /// <summary>
    /// The engine; <paramref name="dataFolder"/> is found as the program finds it when <c>null</c>.
    /// <paramref name="cacheFolder"/> is the speech cache, where revisions are remembered;
    /// <paramref name="delay"/> waits while the program is busy.
    /// </summary>
    public CuelineVoiceEngine(
        HttpClient? http = null, string? dataFolder = null, string? cacheFolder = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http ?? Shared;
        _dataFolder = dataFolder;
        _cacheFolder = cacheFolder;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>The voices the program is built with, listed when it is not running.</summary>
    public static IReadOnlyList<VoiceInfo> BuiltInVoices { get; } =
    [
        Listed("cv-f1", "Justyna"), Listed("cv-f2", "Sylwia"), Listed("cv-f3", "Dorota"), Listed("cv-f4", "Martyna"),
        Listed("cv-m1", "Szymon"), Listed("cv-m2", "Mateusz"), Listed("cv-m3", "Leszek"), Listed("cv-m4", "Igor"),
        Listed("cv-k1", "Henio"), Listed("cv-k2", "Marysia"), Listed("cv-o1", "Henryk"), Listed("cv-o2", "Jadwiga"),
    ];

    /// <inheritdoc />
    public string Extension => "wav";

    /// <inheritdoc />
    public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        => SpeakAsync(text, new VoiceChoice(CloudEngines.CuelineVoice, voice), language, outputPath, cancellationToken);

    /// <inheritdoc />
    public async Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        if (text.Length > MaxCharacters)
            throw new RenderException(
                $"A paragraph of {text.Length} characters is too long for Cueline Voice, which takes at most " +
                $"{MaxCharacters} in one request. Split it into shorter paragraphs.");

        var body = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["input"] = text,
            ["voice"] = voice.Voice,
            ["response_format"] = Extension,
        };

        if (voice.Rate is { } rate)
            body["speed"] = SpeechRate.Multiplier(rate);

        var audio = await SynthesizeAsync(JsonSerializer.Serialize(body), cancellationToken);

        await CloudHttp.WriteAudioAsync(audio, outputPath, "Cueline Voice", voice.Voice, cancellationToken);
    }

    private async Task<byte[]> SynthesizeAsync(string json, CancellationToken cancellationToken)
    {
        var waited = TimeSpan.Zero;

        while (true)
        {
            var server = await ConnectAsync(cancellationToken);

            // A StringContent has a known length; the server refuses a chunked body.
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                return await SendAsync(
                    server, HttpMethod.Post, "/v1/audio/speech", content, SpeechTimeout, SpeechBytes, cancellationToken);
            }
            catch (BusyException ex) when (waited < BusyLimit)
            {
                var wait = ex.RetryAfter ?? DefaultWait;
                wait = wait < ShortestWait ? ShortestWait : wait > LongestWait ? LongestWait : wait;
                waited += wait;

                await _delay(wait, cancellationToken);
            }
            catch (BusyException)
            {
                throw new RenderException(
                    $"Cueline Voice was still busy with other texts after {BusyLimit.TotalMinutes:0} minutes: " +
                    "let it finish, then run this again.");
            }
        }
    }

    /// <summary>
    /// The voice, its revision and everything sent with it: a voice changed by an update of the program
    /// is said again. <c>"cacheAs"</c> still overrides it all. While the program cannot be used, the revision
    /// it last had is taken, so narration already cached is found on a machine without it.
    /// </summary>
    public async ValueTask<string> CacheVoiceAsync(VoiceChoice voice, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        if (voice.CacheAs is { } name)
            return name;

        var revision = await RevisionAsync(voice.Voice, cancellationToken);

        var speed = voice.Rate is { } rate
            ? $",speed={SpeechRate.Multiplier(rate).ToString(CultureInfo.InvariantCulture)}"
            : string.Empty;

        return $"{voice.Voice}@revision={revision},format={Extension}{speed}";
    }

    private async Task<string> RevisionAsync(string voice, CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Id, string Revision, VoiceInfo Info)> voices;

        try
        {
            if (_unanswered is not null && ReadServer() == _unanswered)
                throw new RenderException(_problem!);

            voices = await VoicesAsync(await ConnectAsync(cancellationToken), cancellationToken);
        }
        catch (RenderException ex) when (Known().ContainsKey(voice))
        {
            // Nothing is asked of the program for cached narration, so no trouble with it stops the render;
            // a line that is not cached asks again and fails with the reason.
            (_unanswered, _problem) = (TryReadServer(), ex.Message);

            if (!_noticed)
            {
                _noticed = true;
                Console.Error.WriteLine(
                    "cueline-voice  voice revisions could not be checked, so cached narration is used as last " +
                    $"known. {ex.Message}");
            }

            return Known()[voice];
        }

        var revision = voices.Where(v => v.Id == voice).Select(v => v.Revision).FirstOrDefault()
            ?? throw new RenderException(
                $"Cueline Voice has no voice '{voice}'. It has: {string.Join(", ", voices.Select(v => v.Id))}.");

        Remember(voice, revision);

        return revision;
    }

    private Server? TryReadServer()
    {
        try
        {
            return ReadServer();
        }
        catch (RenderException)
        {
            return null;
        }
    }

    private Dictionary<string, string> Known()
    {
        if (_cacheFolder is null)
            return [];

        try
        {
            return ReadRevisions(Path.Combine(_cacheFolder, RevisionsFile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    private static Dictionary<string, string> ReadRevisions(string path)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [];

    private void Remember(string voice, string revision)
    {
        if (_cacheFolder is null || Known().GetValueOrDefault(voice) == revision)
            return;

        var path = Path.Combine(_cacheFolder, RevisionsFile);
        var part = $"{path}.{Guid.NewGuid():N}.part";

        for (var attempt = 1; attempt <= RememberAttempts; attempt++)
        {
            try
            {
                Directory.CreateDirectory(_cacheFolder);

                // Renders share the cache: the file is read and replaced by one of them at a time. The lock
                // file stays, as deleting it would let two of them hold a lock each.
                using var gate = new FileStream(
                    $"{path}.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

                Dictionary<string, string> known;

                try
                {
                    known = ReadRevisions(path);
                }
                catch (Exception ex) when (ex is FileNotFoundException or JsonException)
                {
                    known = [];
                }

                known[voice] = revision;

                File.WriteAllText(part, JsonSerializer.Serialize(known));
                File.Move(part, path, overwrite: true);

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Held by another render; after the last attempt, a read-only cache too: the render goes
                // on, and the next one writes it.
                Thread.Sleep(RememberWait);
            }
            finally
            {
                if (File.Exists(part))
                    File.Delete(part);
            }
        }
    }

    /// <summary>The running program's voices, or the built-in list when it cannot be asked.</summary>
    public async Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken)
    {
        IReadOnlyList<VoiceInfo> voices;

        try
        {
            voices = [.. (await VoicesAsync(await ConnectAsync(cancellationToken), cancellationToken)).Select(v => v.Info)];
        }
        catch (RenderException ex)
        {
            Console.Error.WriteLine($"cueline-voice  {ex.Message} Showing the built-in list.");
            voices = BuiltInVoices;
        }

        return [.. voices.Where(v => v.Language.Split(", ").Any(l => VoiceInfo.SameLanguage(l, language)))];
    }

    /// <summary>Why the program cannot be used now, or <c>null</c> when it is running and has proved itself.</summary>
    public async Task<string?> ProblemAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ConnectAsync(cancellationToken);

            return null;
        }
        catch (RenderException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// The program's data folder: what <see cref="DataVariable"/> names, otherwise its folder under
    /// <paramref name="localData"/> (<c>LOCALAPPDATA</c> when left out); <c>null</c> when neither is known.
    /// </summary>
    public static string? DataFolder(Func<string, string?> env, string? localData = null)
    {
        if (env(DataVariable) is { Length: > 0 } set)
            return set;

        localData ??= env("LOCALAPPDATA");

        return localData is { Length: > 0 } ? Path.Combine(localData, "CuelineVoice") : null;
    }

    private static VoiceInfo Listed(string id, string name) => new(id, "pl, en", name);

    /// <summary>Reads <c>server.json</c> and checks that what answers there knows the token, without sending it.</summary>
    private async Task<Server> ConnectAsync(CancellationToken cancellationToken)
    {
        var server = ReadServer();
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(NonceBytes));
        var answer = await SendAsync(
            server with { Token = null }, HttpMethod.Get, $"/health?nonce={nonce}", null, IdentityTimeout, IdentityBytes,
            cancellationToken);
        var expected = Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(server.Token!), Encoding.UTF8.GetBytes(nonce)));
        var proof = Parse(answer, root => root.GetProperty("proof").GetString()) ?? string.Empty;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(proof))
            ? server
            : throw new RenderException(
                "What answers at the address in server.json is not Cueline Voice: its proof is wrong, so nothing " +
                $"was sent to it. Close the program and {StartIt} again.");
    }

    private Server ReadServer()
    {
        var folder = _dataFolder
            ?? DataFolder(
                Environment.GetEnvironmentVariable, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
            ?? throw new RenderException(NotRunning);

        try
        {
            using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, ServerFile)));
            var url = info.RootElement.GetProperty("url").GetString();
            var token = info.RootElement.GetProperty("token").GetString();

            if (!Uri.TryCreate(url, UriKind.Absolute, out var address) || string.IsNullOrEmpty(token))
                throw new RenderException(NotRunning);

            // Compared as written: "localhost" and other spellings could lead somewhere else.
            if (url != $"http://127.0.0.1:{address.Port}")
                throw new RenderException(
                    "server.json does not give an address of the form http://127.0.0.1:<port>, so nothing was " +
                    $"sent to it. Close the program and {StartIt} again.");

            if (!info.RootElement.TryGetProperty("apiVersion", out var version) || version.ToString() != ApiVersion)
                throw new RenderException(
                    $"This Cueline reads version {ApiVersion} of the Cueline Voice interface, and server.json does " +
                    "not name it: update Cueline and Cueline Voice, then run this again.");

            return new Server(url, token);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or KeyNotFoundException or InvalidOperationException)
        {
            throw new RenderException(NotRunning);
        }
    }

    private async Task<IReadOnlyList<(string Id, string Revision, VoiceInfo Info)>> VoicesAsync(
        Server server, CancellationToken cancellationToken)
    {
        var answer = await SendAsync(
            server, HttpMethod.Get, "/v1/audio/voices", null, VoicesTimeout, VoicesBytes, cancellationToken);

        return Parse(answer, root => root.GetProperty("voices").EnumerateArray()
            .Select(v =>
            {
                var id = v.GetProperty("id").GetString()!;
                var languages = string.Join(", ", v.GetProperty("languages").EnumerateArray().Select(l => l.GetString()));

                return (id, v.GetProperty("revision").ToString(), new VoiceInfo(id, languages, v.GetProperty("name").GetString()!));
            })
            .ToList());
    }

    private static T Parse<T>(byte[] answer, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(answer);

            return read(document.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new RenderException("Cueline Voice gave an answer Cueline cannot read; is the program up to date?");
        }
    }

    private async Task<byte[]> SendAsync(
        Server server, HttpMethod method, string route, HttpContent? content, TimeSpan timeout, int maxBytes,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, server.Url + route) { Content = content };

        if (server.Token is { } token)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);

        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            await response.Content.LoadIntoBufferAsync(maxBytes, limit.Token);
            var body = await response.Content.ReadAsByteArrayAsync(limit.Token);

            if (response.IsSuccessStatusCode)
                return body;

            var (code, message) = Refusal(body);

            throw code == "busy"
                ? new BusyException(Explain((int)response.StatusCode, code, message), RetryAfter(response))
                : new RenderException(Explain((int)response.StatusCode, code, message));
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new RenderException(
                "What answers at the address in server.json sent more than Cueline Voice does, so it was not read. " +
                $"Close the program and {StartIt} again.");
        }
        catch (HttpRequestException)
        {
            throw new RenderException(NotRunning);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RenderException("Cueline Voice did not answer in time.");
        }
    }

    // Retry-After is seconds or an HTTP date (RFC 9110); the caller keeps the wait within its bounds.
    private static TimeSpan? RetryAfter(HttpResponseMessage response)
        => response.Headers.RetryAfter is not { } header ? null
            : header.Delta ?? (header.Date is { } date ? date - DateTimeOffset.UtcNow : null);

    private static (string Code, string Message) Refusal(byte[] body)
    {
        try
        {
            return Parse(body, root => (
                root.GetProperty("error").GetProperty("code").GetString() ?? string.Empty,
                root.GetProperty("error").GetProperty("message").GetString() ?? string.Empty));
        }
        catch (RenderException)
        {
            // Not the program's shape of error: the status alone is said.
            return (string.Empty, string.Empty);
        }
    }

    /// <summary>What a refusal means, decided by <c>error.code</c>.</summary>
    private static string Explain(int status, string code, string message)
    {
        return code switch
        {
            "busy" => "Cueline Voice is busy with other texts: wait and run this again.",
            "model_not_ready" =>
                $"Cueline Voice's speech model is not installed: close the program, {StartIt} to finish the " +
                "installation, then run this again.",
            "unsupported_device" => $"Cueline Voice cannot use this computer's graphics card. {message}",
            "voice_not_found" => $"Cueline Voice has no such voice; see: cueline voices --engine cueline-voice. {message}",
            "unauthorized" => "Cueline Voice refused the token, probably because it was restarted: run this again.",
            _ => $"Cueline Voice failed (HTTP {status} {code}). {message}".TrimEnd(),
        };
    }

    private sealed record Server(string Url, string? Token);

    private sealed class BusyException(string message, TimeSpan? retryAfter) : RenderException(message)
    {
        public TimeSpan? RetryAfter { get; } = retryAfter;
    }
}
