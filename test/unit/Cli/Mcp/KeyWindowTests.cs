using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Cli.Mcp;

namespace Cueline.Tests;

/// <summary>The page a person pastes a key into, so it never passes through the chat.</summary>
public sealed class KeyWindowTests : IDisposable
{
    private const string Name = "A_SPEECH_KEY";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private string Store => Path.Combine(_folder, "secrets.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>
    /// Why: a key cut to size would be stored as if it were whole, and fail much later with nothing to
    /// say why. A form heavier than any key is refused with 413 — whether it says its length up front
    /// or is sent in chunks — and nothing is saved until a form that fits comes.
    /// </summary>
    [Fact]
    public async Task A_form_heavier_than_any_key_is_refused_whole()
    {
        Task<(HttpStatusCode Declared, HttpStatusCode Chunked)>? person = null;

        var saved = await KeyWindow.AskAsync(
            "A key", [], [new KeyWindow.Field(Name, "Key", Hidden: true)], Store,
            address => person = SendAsync(address),
            TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        var (declared, chunked) = await person!;

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, declared);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, chunked);
        Assert.Equal([Name], saved);
        Assert.Equal("fits", JsonNode.Parse(File.ReadAllText(Store))![Name]!.GetValue<string>());

        static async Task<(HttpStatusCode, HttpStatusCode)> SendAsync(string address)
        {
            using var http = new HttpClient();
            var heavy = $"{Name}={new string('k', 20_000)}";

            using var declaredForm = new StringContent(heavy, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded");
            var declared = (await http.PostAsync(new Uri(address), declaredForm)).StatusCode;

            using var chunkedForm = new StreamContent(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(heavy)));
            chunkedForm.Headers.ContentType = new("application/x-www-form-urlencoded");
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address)) { Content = chunkedForm };
            request.Headers.TransferEncodingChunked = true;
            var chunked = (await http.SendAsync(request)).StatusCode;

            using var fits = new FormUrlEncodedContent(new Dictionary<string, string> { [Name] = "fits" });
            (await http.PostAsync(new Uri(address), fits)).EnsureSuccessStatusCode();

            return (declared, chunked);
        }
    }

    /// <summary>
    /// Why: a store that cannot be read makes saving throw, and the browser was left loading for ever
    /// with nothing to say the key is not kept. It is told with a 500 that does not repeat the key, the
    /// caller still gets the exception, and the broken store is left as it was for a person to repair.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_key_that_cannot_be_saved_is_answered_with_500_and_thrown_on()
    {
        const string Key = "the-pasted-value";
        const string Broken = "{ broken";

        Directory.CreateDirectory(_folder);
        File.WriteAllText(Store, Broken);

        Task<(HttpStatusCode Status, string Body)>? person = null;

        await Assert.ThrowsAnyAsync<JsonException>(() => KeyWindow.AskAsync(
            "A key", [], [new KeyWindow.Field(Name, "Key", Hidden: true)], Store,
            address => person = SendAsync(address),
            TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        var (status, body) = await person!;

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Contains("The key could not be saved", body);
        Assert.DoesNotContain(Key, body);
        Assert.Equal(Broken, File.ReadAllText(Store));

        static async Task<(HttpStatusCode, string)> SendAsync(string address)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var form = new FormUrlEncodedContent(new Dictionary<string, string> { [Name] = Key });
            using var response = await http.PostAsync(new Uri(address), form);

            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }
    }
}
