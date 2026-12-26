using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// "engine": "cueline-voice". The program is a fake handler and its data folder a temporary one: no
/// network and no real program. The console and the environment are the process's own, so these run alone.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class CuelineVoiceEngineTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeVoiceServer _server = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Language Polish => Language.Parse("pl");

    private string Data => Path.Combine(_temp, "data");

    private string Cache => Path.Combine(_temp, "cache");

    public CuelineVoiceEngineTests() => WriteServerJson(Data, 5001, _server.Token);

    public void Dispose()
    {
        _server.Dispose();
        _temp.Dispose();
    }

    /// <summary>Why: the port and the token are new at every start of the program.</summary>
    [Fact]
    public async Task Reads_server_json_again_for_every_call()
    {
        var engine = Engine();

        await Speak(engine);
        _server.Token = "second-token";
        WriteServerJson(Data, 5002, _server.Token);
        await Speak(engine);

        var posts = _server.Posts;
        Assert.Equal([5001, 5002], posts.Select(p => p.Uri.Port));
        Assert.Equal("Bearer second-token", posts[1].Authorization);
    }

    [Fact]
    public async Task Takes_the_data_folder_from_the_variable()
    {
        var before = Environment.GetEnvironmentVariable(CuelineVoiceEngine.DataVariable);
        var moved = Path.Combine(_temp, "moved");
        WriteServerJson(moved, 5003, _server.Token);

        try
        {
            Environment.SetEnvironmentVariable(CuelineVoiceEngine.DataVariable, moved);

            Assert.Null(await new CuelineVoiceEngine(_server.Client).ProblemAsync(Ct));
        }
        finally
        {
            Environment.SetEnvironmentVariable(CuelineVoiceEngine.DataVariable, before);
        }

        Assert.Equal(5003, Assert.Single(_server.Requests).Uri.Port);
    }

    /// <summary>
    /// Why: the token goes only to what has proved it knows it, and the proof itself never carries it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Proves_the_server_before_sending_the_token()
    {
        await Speak(Engine());

        var health = _server.Requests[0];
        Assert.Equal("/health", health.Uri.AbsolutePath);
        Assert.Null(health.Authorization);
        Assert.InRange(health.Uri.Query["?nonce=".Length..].Length, 16, 128);
        Assert.Equal($"Bearer {_server.Token}", Assert.Single(_server.Posts).Authorization);
    }

    /// <summary>
    /// Why: whatever took over the port would be given the token and the narration.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Never_sends_the_token_to_a_server_with_a_wrong_proof()
    {
        _server.ProofKey = "another-token";

        var refused = await Assert.ThrowsAsync<RenderException>(() => Speak(Engine()));
        await Engine().ListVoicesAsync(null, Ct);

        Assert.Contains("proof is wrong", refused.Message, StringComparison.Ordinal);
        Assert.All(_server.Requests, r => Assert.Null(r.Authorization));
        Assert.All(_server.Requests, r => Assert.Equal("/health", r.Uri.AbsolutePath));
    }

    /// <summary>Why: the program refuses a chunked body, so the length has to be known.</summary>
    [Fact]
    public async Task Posts_the_speech_request_as_json_of_known_length()
    {
        await Speak(Engine(), rate: "+10%");

        var post = Assert.Single(_server.Posts);
        Assert.Equal("/v1/audio/speech", post.Uri.AbsolutePath);
        Assert.Equal("application/json", post.ContentType);
        Assert.False(post.Chunked);
        Assert.Equal(Encoding.UTF8.GetByteCount(post.Body!), post.Length);

        using var body = JsonDocument.Parse(post.Body!);
        Assert.Equal("Zażółć.", body.RootElement.GetProperty("input").GetString());
        Assert.Equal("cv-f1", body.RootElement.GetProperty("voice").GetString());
        Assert.Equal("wav", body.RootElement.GetProperty("response_format").GetString());
        Assert.Equal(1.1, body.RootElement.GetProperty("speed").GetDouble(), 3);
    }

    [Fact]
    public async Task Leaves_speed_out_without_a_rate()
    {
        await Speak(Engine());

        using var body = JsonDocument.Parse(Assert.Single(_server.Posts).Body!);
        Assert.False(body.RootElement.TryGetProperty("speed", out _));
    }

    [Theory]
    [InlineData("busy", "still busy with other texts")]
    [InlineData("model_not_ready", "model is not installed")]
    public async Task Says_what_a_refusal_means(string code, string expected)
    {
        _server.Refusal = code;

        var refused = await Assert.ThrowsAsync<RenderException>(() => Speak(Engine()));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a long paragraph on a slow card takes many minutes.</summary>
    [Fact]
    public void Waits_thirty_minutes_for_an_answer()
    {
        var shared = typeof(CuelineVoiceEngine).GetField("Shared", BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.Equal(TimeSpan.FromMinutes(30), ((HttpClient)shared.GetValue(null)!).Timeout);
    }

    [Fact]
    public async Task Refuses_a_paragraph_over_the_limit_without_asking_the_program()
    {
        var refused = await Assert.ThrowsAsync<RenderException>(
            () => Speak(Engine(), text: new string('a', CuelineVoiceEngine.MaxCharacters + 1)));

        Assert.Contains("4097 characters is too long", refused.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task Keys_the_cache_by_voice_revision_format_and_speed()
    {
        var engine = Engine();
        var voice = new VoiceChoice("cueline-voice", "cv-f1");

        var first = await engine.CacheVoiceAsync(voice, Ct);
        var faster = await engine.CacheVoiceAsync(voice with { Rate = "+10%" }, Ct);
        var other = await engine.CacheVoiceAsync(voice with { Voice = "cv-m1" }, Ct);
        _server.Revision = "2";
        var updated = await engine.CacheVoiceAsync(voice, Ct);

        Assert.Equal("cv-f1@revision=1,format=wav", first);
        Assert.Equal("cv-f1@revision=1,format=wav,speed=1.1", faster);
        Assert.Equal("cv-m1@revision=1,format=wav", other);
        Assert.Equal("cv-f1@revision=2,format=wav", updated);
    }

    [Fact]
    public async Task Says_a_sentence_again_only_when_the_text_or_the_revision_changes()
    {
        var first = await Sample("Raz.");
        var same = await Sample("Raz.");
        var text = await Sample("Dwa.");
        _server.Revision = "2";
        var revised = await Sample("Raz.");

        Assert.Equal(first, same);
        Assert.NotEqual(first, text);
        Assert.NotEqual(first, revised);
        Assert.Equal(3, _server.Posts.Count);
    }

    /// <summary>Why: narration already cached is used on a machine where the program is not running.</summary>
    [Fact]
    public async Task Uses_the_cache_with_one_notice_while_the_program_is_off()
    {
        var first = await Sample("Raz.");
        var second = await Sample("Dwa.");
        _server.Down = true;

        using var console = new ConsoleCapture();
        var engine = Engine();

        Assert.Equal(first, await Sample("Raz.", engine));
        Assert.Equal(second, await Sample("Dwa.", engine));
        Assert.True(File.Exists(Path.Combine(Cache, CuelineVoiceEngine.RevisionsFile)));
        Assert.Single(console.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("cached narration is used", console.Error, StringComparison.Ordinal);
        Assert.Equal(2, _server.Posts.Count);
    }

    [Fact]
    public async Task Asks_to_start_the_program_when_it_is_off_and_nothing_is_cached()
    {
        _server.Down = true;

        var refused = await Assert.ThrowsAsync<RenderException>(() => Sample("Raz."));

        Assert.Contains("is not running: double-click cueline-voice.cmd", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lists_twelve_voices_with_names(bool running)
    {
        _server.Down = !running;

        using var console = new ConsoleCapture();
        var voices = await Engine().ListVoicesAsync("pl", Ct);

        Assert.Equal(12, voices.Count);
        Assert.Equal(running ? "Api cv-f1" : "Justyna", voices.Single(v => v.Id == "cv-f1").Description);
        Assert.Equal(!running, console.Error.Contains("built-in list", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_voices_command_prints_the_offline_list()
    {
        var before = Environment.GetEnvironmentVariable(CuelineVoiceEngine.DataVariable);
        var render = Render();
        var output = new StringWriter();

        try
        {
            Environment.SetEnvironmentVariable(CuelineVoiceEngine.DataVariable, Path.Combine(_temp, "nothing"));
            using var console = new ConsoleCapture();

            await Voices.ListAsync(render, Polish, engine: null, output, _server.Client);
        }
        finally
        {
            Environment.SetEnvironmentVariable(CuelineVoiceEngine.DataVariable, before);
        }

        Assert.Contains("12 voice(s)", output.ToString(), StringComparison.Ordinal);
        Assert.All(CuelineVoiceEngine.BuiltInVoices, v => Assert.Contains(v.Description!, output.ToString(), StringComparison.Ordinal));
        Assert.Empty(_server.Requests);
    }

    [Theory]
    [InlineData(null, "cueline-voice    running")]
    [InlineData("Cueline Voice is not running.", "cueline-voice    MISSING")]
    [InlineData("Cueline Voice is not running.", "cueline-voice    WARNING — installed, not running", true)]
    public async Task Doctor_says_whether_the_program_runs(string? problem, string expected, bool installed = false)
    {
        Render();
        var output = new StringWriter();
        var machine = new FakeMachine(HostOs.Windows)
        {
            CuelineVoiceProblem = problem,
            Variables = { [CuelineVoiceEngine.DataVariable] = installed ? Data : Path.Combine(_temp, "nothing") },
        };

        await Doctor.RunAsync(_temp, new Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        Assert.Contains(expected, output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_dry_run_of_the_install_asks_nothing_of_the_program()
    {
        var machine = new FakeMachine(HostOs.Windows)
        {
            Hardware = new Cueline.Cli.VoiceHardware(32L << 30, 100_000_000_000, "NVIDIA GeForce RTX 4070, 12282 MiB, 8.9, 581.29"),
            Variables = { ["LOCALAPPDATA"] = Path.Combine(_temp, "local") },
        };
        var output = new StringWriter();

        var exit = await Install.RunAsync("cueline-voice", true, machine, _temp.Created(), output, http: _server.Client);

        Assert.Equal(0, exit);
        Assert.Empty(_server.Requests);
        Assert.Empty(machine.Ran);
        Assert.Equal([Data], Directory.EnumerateFileSystemEntries(_temp));
    }

    private readonly List<TimeSpan> _waited = [];

    private CuelineVoiceEngine Engine() => new(_server.Client, Data, Cache, FakeHttp.NoWait(_waited));

    /// <summary>Why: a busy program says when to come back; the render waits that long and goes on.</summary>
    [Fact]
    public async Task A_busy_program_is_asked_again_after_its_retry_after()
    {
        (_server.BusyTimes, _server.RetryAfter) = (2, TimeSpan.FromSeconds(7));

        await Speak(Engine());

        Assert.Equal([TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7)], _waited);
        Assert.Equal(3, _server.Posts.Count);
    }

    [Fact]
    public async Task A_program_busy_past_the_limit_is_given_up_on()
    {
        (_server.BusyTimes, _server.RetryAfter) = (int.MaxValue, TimeSpan.FromSeconds(30));

        var refused = await Assert.ThrowsAsync<RenderException>(() => Speak(Engine()));

        Assert.Contains("still busy", refused.Message, StringComparison.Ordinal);
        Assert.Equal(4, _waited.Count);
    }

    /// <summary>
    /// Why: an edited server file would send the token and the narration to another address.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("http://127.0.0.1:5001", "2", "version 1")]
    [InlineData("http://127.0.0.1:5001", null, "version 1")]
    [InlineData("http://localhost:5001", "1", "http://127.0.0.1:<port>")]
    [InlineData("https://127.0.0.1:5001", "1", "http://127.0.0.1:<port>")]
    [InlineData("http://10.0.0.5:5001", "1", "http://127.0.0.1:<port>")]
    public async Task Another_version_or_address_is_refused_before_anything_is_sent(string url, string? version, string said)
    {
        File.WriteAllText(
            Path.Combine(Data, "server.json"),
            JsonSerializer.Serialize(new { url, token = _server.Token, apiVersion = version }));

        var refused = await Assert.ThrowsAsync<RenderException>(() => Speak(Engine()));

        Assert.Contains(said, refused.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    /// <summary>
    /// Why: whatever took over the port must not be able to fill the memory.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_answer_larger_than_the_program_sends_is_not_read(bool withLength)
    {
        _server.Health = () => withLength
            ? new ByteArrayContent(new byte[5000])
            : new StreamContent(new UnknownLength(new byte[5000]));

        var refused = await Assert.ThrowsAsync<RenderException>(() => Speak(Engine()));

        Assert.Contains("sent more than Cueline Voice does", refused.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Posts);
    }

    /// <summary>
    /// Why: Retry-After may name a moment instead of seconds; the wait stays within 1 to 30 s.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(12, 9, 12)]
    [InlineData(-60, 1, 1)]
    [InlineData(3600, 30, 30)]
    public async Task A_retry_after_date_is_kept_within_bounds(int fromNow, int least, int most)
    {
        (_server.BusyTimes, _server.RetryAt) = (1, DateTimeOffset.UtcNow.AddSeconds(fromNow));

        await Speak(Engine());

        Assert.InRange(Assert.Single(_waited), TimeSpan.FromSeconds(least), TimeSpan.FromSeconds(most));
    }

    /// <summary>Why: renders running together share the cache, and none may lose another's revision.</summary>
    [Fact]
    public async Task Revisions_remembered_at_once_are_all_kept()
    {
        var voices = CuelineVoiceEngine.BuiltInVoices.Select(v => v.Id).ToList();

        await Task.WhenAll(voices.Select(voice => Task.Run(
            async () => await Engine().CacheVoiceAsync(new VoiceChoice("cueline-voice", voice), Ct), Ct)));

        var kept = JsonSerializer.Deserialize<Dictionary<string, string>>(
            await File.ReadAllTextAsync(Path.Combine(Cache, CuelineVoiceEngine.RevisionsFile), Ct))!;

        Assert.Equal(voices.Order(StringComparer.Ordinal), kept.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>A body that does not say how long it is.</summary>
    private sealed class UnknownLength(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    /// <summary>Why: another program on the old port must neither get the token nor stop cached narration.</summary>
    [Fact]
    public async Task A_port_taken_by_another_program_still_renders_from_the_cache()
    {
        var first = await Sample("Raz.");
        _server.ProofKey = "somebody-else";
        using var console = new ConsoleCapture();

        Assert.Equal(first, await Sample("Raz.", Engine()));
        Assert.Single(_server.Posts);
    }

    private Task Speak(CuelineVoiceEngine engine, string text = "Zażółć.", string? rate = null)
        => engine.SpeakAsync(
            text, new VoiceChoice("cueline-voice", "cv-f1") { Rate = rate }, Polish, Path.Combine(_temp, "clip.wav"), Ct);

    private Task<string> Sample(string text, CuelineVoiceEngine? engine = null)
    {
        var used = engine ?? Engine();

        return Voices.SampleAsync(
            Render(), new VoiceChoice("cueline-voice", "cv-f1"), Polish, Path.Combine(_temp, "samples"), _ => used, text);
    }

    private RenderConfig Render()
    {
        File.WriteAllText(
            Path.Combine(_temp.Created(), ProjectConfig.FileName),
            """{ "languages": ["pl"], "voices": { "pl": { "engine": "cueline-voice", "voice": "cv-f1" } } }""");

        return ProjectConfig.Load(_temp).ForRendering(_temp);
    }

    private static void WriteServerJson(string folder, int port, string token)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "server.json"),
            JsonSerializer.Serialize(new { url = $"http://127.0.0.1:{port}", token, apiVersion = "1" }));
    }

    /// <summary>
    /// Why: narration read on this computer stays on it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Nothing_is_asked_of_any_address_but_this_computer()
    {
        var engine = Engine();

        await Speak(engine);
        await engine.CacheVoiceAsync(new VoiceChoice("cueline-voice", "cv-f1"), Ct);

        Assert.NotEmpty(_server.Requests);
        Assert.All(_server.Requests, r => Assert.Equal("127.0.0.1", r.Uri.Host));
    }

    /// <summary>The program as its HTTP interface shows it, keeping what it was asked.</summary>
    private sealed class FakeVoiceServer : HttpMessageHandler
    {
        public string Token { get; set; } = "first-token";

        /// <summary>What the proof is made with, when not the token.</summary>
        public string? ProofKey { get; set; }

        public string Revision { get; set; } = "1";

        public string? Refusal { get; set; }

        public bool Down { get; set; }

        public int BusyTimes { get; set; }

        public TimeSpan RetryAfter { get; set; }

        public DateTimeOffset? RetryAt { get; set; }

        public Func<HttpContent>? Health { get; set; }

        public List<Seen> Requests { get; } = [];

        public List<Seen> Posts => [.. Requests.Where(r => r.Method == HttpMethod.Post)];

        public HttpClient Client => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Down)
                throw new HttpRequestException("refused");

            var length = request.Content?.Headers.ContentLength;
            var seen = new Seen(
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                request.Content?.Headers.ContentType?.MediaType,
                length,
                request.Headers.TransferEncodingChunked == true,
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));

            lock (Requests)
                Requests.Add(seen);

            switch (request.RequestUri!.AbsolutePath)
            {
                case "/health" when Health is not null:
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = Health() };
                case "/health":
                    var nonce = request.RequestUri.Query["?nonce=".Length..];
                    var proof = Convert.ToHexStringLower(
                        HMACSHA256.HashData(Encoding.UTF8.GetBytes(ProofKey ?? Token), Encoding.UTF8.GetBytes(nonce)));

                    return Json(HttpStatusCode.OK, new { proof });
                case "/v1/audio/voices":
                    var voices = CuelineVoiceEngine.BuiltInVoices.Select(v => new
                    {
                        id = v.Id,
                        name = $"Api {v.Id}",
                        languages = new[] { "pl", "en" },
                        revision = Revision,
                    });

                    return Json(HttpStatusCode.OK, new { voices });
                default:
                    if (BusyTimes-- > 0)
                    {
                        var busy = Json(HttpStatusCode.ServiceUnavailable, new { error = new { code = "busy", message = "no" } });
                        busy.Headers.RetryAfter = RetryAt is { } at
                            ? new System.Net.Http.Headers.RetryConditionHeaderValue(at)
                            : new System.Net.Http.Headers.RetryConditionHeaderValue(RetryAfter);

                        return busy;
                    }

                    return Refusal is { } code
                        ? Json(HttpStatusCode.ServiceUnavailable, new { error = new { code, message = "no" } })
                        : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("RIFF-fake"u8.ToArray()) };
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, object body)
            => new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

        public sealed record Seen(
            HttpMethod Method, Uri Uri, string? Authorization, string? ContentType, long? Length, bool Chunked, string? Body);
    }
}
