using System.Net;
using System.Text;

using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// Stands in for a speech service: answers each request with the next answer it was given and keeps
/// what was asked, so a test can check the request without a key and without the network.
/// </summary>
internal sealed class FakeHttp : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> answers = new();

    public List<Seen> Requests { get; } = [];

    public HttpClient Client => new(this);

    public FakeHttp Answer(HttpStatusCode status, byte[] body, string type = "audio/mpeg")
    {
        answers.Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(body) { Headers = { { "Content-Type", type } } },
        });

        return this;
    }

    public FakeHttp Answer(HttpStatusCode status, string json)
        => Answer(status, Encoding.UTF8.GetBytes(json), "application/json");

    public FakeHttp Audio() => Answer(HttpStatusCode.OK, Encoding.ASCII.GetBytes("ID3-fake-mp3"));

    /// <summary>Answers with a status and a Retry-After header asking for <paramref name="wait"/>.</summary>
    public FakeHttp Busy(HttpStatusCode status, TimeSpan wait)
    {
        answers.Enqueue(() =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent("{}") };

            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(wait);

            return response;
        });

        return this;
    }

    /// <summary>Answers with a status and a Retry-After header naming the moment <paramref name="until"/>.</summary>
    public FakeHttp Busy(HttpStatusCode status, DateTimeOffset until)
    {
        answers.Enqueue(() =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent("{}") };

            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(until);

            return response;
        });

        return this;
    }

    /// <summary>Fails the next request the way a dropped connection does.</summary>
    public FakeHttp Fail(Exception exception)
    {
        answers.Enqueue(() => throw exception);

        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers
            .Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);

        Requests.Add(new Seen(
            request.Method,
            request.RequestUri!,
            headers,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));

        return answers.Count > 0
            ? answers.Dequeue()()
            : throw new InvalidOperationException($"No answer left for {request.Method} {request.RequestUri}.");
    }

    public sealed record Seen(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string? Body);

    /// <summary>Waiting that does not wait, and remembers how long it was asked to.</summary>
    public static Func<TimeSpan, CancellationToken, Task> NoWait(List<TimeSpan>? waited = null)
        => (delay, _) =>
        {
            waited?.Add(delay);

            return Task.CompletedTask;
        };

    /// <summary>Secrets from a dictionary standing in for the environment, and an empty user-secrets folder.</summary>
    public static SpeechSecrets Secrets(Dictionary<string, string> environment, string? secretsId = null, string? userSecretsRoot = null)
        => new(
            secretsId,
            name => environment.TryGetValue(name, out var value) ? value : null,
            userSecretsRoot ?? Path.Combine(Path.GetTempPath(), "cueline-tests", "no-user-secrets", Guid.NewGuid().ToString("N")));
}
