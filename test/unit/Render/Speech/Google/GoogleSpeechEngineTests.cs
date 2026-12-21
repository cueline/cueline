using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class GoogleSpeechEngineTests : IDisposable
{
    private const string Key = "google-test-key-0000";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: "engine": "google" with an API key has to send what text:synthesize takes — the key in
    /// X-Goog-Api-Key (never in the URL, where proxies log it), the voice name with the language read
    /// from it, MP3, the project's rate as speakingRate — and write the base64 audio that comes back.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Sends_the_voice_and_rate_with_the_api_key_and_writes_the_decoded_audio()
    {
        var audio = Encoding.ASCII.GetBytes("ID3-fake-mp3");
        var http = new FakeHttp().Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{Convert.ToBase64String(audio)}}" }""");
        var output = Path.Combine(folder, "clip.mp3");

        await Engine(http).SpeakAsync(
            "Otwórz listę.", new VoiceChoice("google", "pl-PL-Wavenet-A") { Rate = "0.9" }, Language.Parse("pl"), output, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal("https://texttospeech.googleapis.com/v1/text:synthesize", request.Uri.ToString());
        Assert.Equal(Key, request.Headers["X-Goog-Api-Key"]);
        Assert.DoesNotContain(Key, request.Uri.ToString());

        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("Otwórz listę.", body.RootElement.GetProperty("input").GetProperty("text").GetString());
        Assert.Equal("pl-PL", body.RootElement.GetProperty("voice").GetProperty("languageCode").GetString());
        Assert.Equal("pl-PL-Wavenet-A", body.RootElement.GetProperty("voice").GetProperty("name").GetString());
        Assert.Equal("MP3", body.RootElement.GetProperty("audioConfig").GetProperty("audioEncoding").GetString());
        Assert.Equal(0.9, body.RootElement.GetProperty("audioConfig").GetProperty("speakingRate").GetDouble(), 3);
        Assert.Equal(audio, File.ReadAllBytes(output));
    }

    /// <summary>
    /// Why: Google answers a wrong API key with HTTP 400 "API key not valid", not 401. That has to be
    /// read as a refused key — naming the setting and the usual causes (API not enabled, no billing) —
    /// and not as "the voice does not exist".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Reads_a_400_about_the_key_as_a_refused_key()
    {
        var http = new FakeHttp().Answer(
            HttpStatusCode.BadRequest, """{ "error": { "code": 400, "message": "API key not valid. Please pass a valid API key.", "status": "INVALID_ARGUMENT" } }""");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Engine(http).SpeakAsync("Hi.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("refused", error.Message);
        Assert.Contains("CUELINE_GOOGLE_TTS_API_KEY", error.Message);
        Assert.Contains("billing", error.Message);
        Assert.DoesNotContain(Key, error.Message);
    }

    /// <summary>
    /// Why: with neither an API key nor a service account, the message names both ways in — the
    /// variable for the key, the user-secrets command, and GOOGLE_APPLICATION_CREDENTIALS — and nothing
    /// is sent.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Names_both_ways_to_sign_in_when_there_is_neither()
    {
        var http = new FakeHttp();

        var error = await Assert.ThrowsAsync<RenderException>(
            () => new GoogleSpeechEngine(FakeHttp.Secrets([]), http.Client, FakeHttp.NoWait())
                .SpeakAsync("Hi.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("CUELINE_GOOGLE_TTS_API_KEY", error.Message);
        Assert.Contains("dotnet user-secrets set CUELINE_GOOGLE_TTS_API_KEY", error.Message);
        Assert.Contains("GOOGLE_APPLICATION_CREDENTIALS", error.Message);
        Assert.Empty(http.Requests);
    }

    /// <summary>
    /// Why: organisations that forbid API keys use a service account. Without any Google package,
    /// Cueline has to sign a JWT with the account's key (RS256, cloud-platform scope, the account's
    /// token_uri as audience), exchange it for a token, and send the token as Bearer — and keep the
    /// token for the next sentence instead of signing in for each one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Signs_in_with_a_service_account_once_and_sends_the_token()
    {
        using var rsa = RSA.Create(2048);
        var file = Path.Combine(folder, "account.json");

        Directory.CreateDirectory(folder);
        File.WriteAllText(file, new JsonObject
        {
            ["type"] = "service_account",
            ["client_email"] = "films@project.iam.gserviceaccount.com",
            ["private_key"] = rsa.ExportPkcs8PrivateKeyPem(),
            ["token_uri"] = "https://oauth2.googleapis.com/token",
        }.ToJsonString());

        var audio = Convert.ToBase64String(Encoding.ASCII.GetBytes("ID3"));
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "access_token": "token-123", "expires_in": 3600, "token_type": "Bearer" }""")
            .Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{audio}}" }""")
            .Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{audio}}" }""");
        var engine = new GoogleSpeechEngine(
            FakeHttp.Secrets(new() { ["GOOGLE_APPLICATION_CREDENTIALS"] = file }), http.Client, FakeHttp.NoWait());

        await engine.SpeakAsync("One.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Path.Combine(folder, "1.mp3"), Ct);
        await engine.SpeakAsync("Two.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Path.Combine(folder, "2.mp3"), Ct);

        Assert.Equal(3, http.Requests.Count);
        Assert.Equal("https://oauth2.googleapis.com/token", http.Requests[0].Uri.ToString());
        Assert.Equal("Bearer token-123", http.Requests[1].Headers["Authorization"]);
        Assert.Equal("Bearer token-123", http.Requests[2].Headers["Authorization"]);

        var form = http.Requests[0].Body!.Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        Assert.Equal("urn:ietf:params:oauth:grant-type:jwt-bearer", form["grant_type"]);

        var parts = form["assertion"].Split('.');
        Assert.True(rsa.VerifyData(
            Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), FromBase64Url(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        using var claims = JsonDocument.Parse(FromBase64Url(parts[1]));
        Assert.Equal("films@project.iam.gserviceaccount.com", claims.RootElement.GetProperty("iss").GetString());
        Assert.Equal("https://www.googleapis.com/auth/cloud-platform", claims.RootElement.GetProperty("scope").GetString());
        Assert.Equal("https://oauth2.googleapis.com/token", claims.RootElement.GetProperty("aud").GetString());
    }

    /// <summary>
    /// Why: "cueline voices --engine google --lang pl" has to list only Polish voices, by the name
    /// that goes in "voice", with the kind of voice — which is also its price class.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Lists_the_voices_for_one_language()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.OK, """
            { "voices": [
              { "name": "pl-PL-Wavenet-A", "languageCodes": ["pl-PL"], "ssmlGender": "FEMALE" },
              { "name": "en-US-Neural2-F", "languageCodes": ["en-US"], "ssmlGender": "FEMALE" }
            ] }
            """);

        var voices = await Engine(http).ListVoicesAsync("pl", Ct);

        var voice = Assert.Single(voices);
        Assert.Equal("pl-PL-Wavenet-A", voice.Id);
        Assert.Contains("WaveNet", voice.Description);
        Assert.Equal("https://texttospeech.googleapis.com/v1/voices?languageCode=pl", Assert.Single(http.Requests).Uri.ToString());
    }

    private static GoogleSpeechEngine Engine(FakeHttp http)
        => new(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = Key }), http.Client, FakeHttp.NoWait());

    private static byte[] FromBase64Url(string text)
    {
        var padded = text.Replace('-', '+').Replace('_', '/');

        return Convert.FromBase64String(padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '='));
    }
}
