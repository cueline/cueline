using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>
/// The few things every speech service over HTTPS needs: one shared client, patience when the
/// service says it is busy, and an error message that says what the service said — never the key.
/// </summary>
internal static class CloudHttp
{
    /// <summary>
    /// One client for the whole process. A client per sentence leaves a socket behind per sentence,
    /// and a film is a few hundred sentences.
    /// <para>
    /// No redirects: a request carries a key and the narration's text, and neither goes to an address
    /// the service did not give as its own. A 3xx answer is reported as a failure.
    /// </para>
    /// </summary>
    public static readonly HttpClient Shared =
        new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(100) };

    /// <summary>How many times a request is sent before giving up.</summary>
    public const int Attempts = 6;

    /// <summary>
    /// The longest single wait, whatever a service's <c>Retry-After</c> says. A header asking for an
    /// hour would otherwise hold a render for an hour with nothing on the screen but one line.
    /// </summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(120);

    /// <summary>All the waiting one request may do, together. Past it the run stops and says why.</summary>
    public static readonly TimeSpan TotalWait = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How an engine says it gave up on a busy service. Not a count of attempts: the total wait can end
    /// the retrying before <see cref="Attempts"/> is reached, and the message must not claim more.
    /// </summary>
    public static readonly string GaveUp = $"after asking again for up to {TotalWait.TotalMinutes:0} minutes";

    /// <summary>What every request says it comes from.</summary>
    private static readonly ProductInfoHeaderValue Agent = new("cueline", "1");

    /// <summary>Waits for real. Tests pass one that returns at once.</summary>
    public static Task Wait(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);

    /// <summary>
    /// Sends a request, and again after a growing wait while the service is busy or failing for reasons
    /// of its own (429, 500, 502, 503, 504, a dropped connection, a timeout): a render asks for sentence
    /// after sentence, and every service has rate limits and bad minutes.
    /// <para>
    /// A failure to connect is reported by the service's name and the kind of failure only: the
    /// exception's message names the host, and an Azure host is built from a region that may be a key.
    /// </para>
    /// </summary>
    public static Task<HttpResponseMessage> SendAsync(
        HttpClient http,
        Func<HttpRequestMessage> request,
        string service,
        Func<TimeSpan, CancellationToken, Task> wait,
        CancellationToken cancellationToken)
        => SendAsync(http, request, service, wait, idempotent: true, cancellationToken);

    /// <summary>
    /// Sends a request that must not be done twice — one that creates something on the account — and
    /// sends it again only when the service provably did not process it: 429, 503 with
    /// <c>Retry-After</c>, or a connection that failed before the request left.
    /// <para>
    /// Any other server error is handed back as it is, and a connection lost or a timeout after the
    /// request was sent throws <see cref="UnconfirmedRequestException"/>: the service may have done it,
    /// and only the caller can look whether it did before asking again.
    /// </para>
    /// </summary>
    public static Task<HttpResponseMessage> SendNonIdempotentAsync(
        HttpClient http,
        Func<HttpRequestMessage> request,
        string service,
        Func<TimeSpan, CancellationToken, Task> wait,
        CancellationToken cancellationToken)
        => SendAsync(http, request, service, wait, idempotent: false, cancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient http,
        Func<HttpRequestMessage> request,
        string service,
        Func<TimeSpan, CancellationToken, Task> wait,
        bool idempotent,
        CancellationToken cancellationToken)
    {
        var waited = TimeSpan.Zero;

        for (var attempt = 1; ; attempt++)
        {
            var (response, failure, sent) = await TryOnceAsync(http, request, cancellationToken);

            if (response is not null && !(idempotent ? Retryable(response) : NotProcessed(response)))
                return response;

            // The request left and no answer came back: the service may have done it.
            if (response is null && sent && !idempotent)
            {
                throw new UnconfirmedRequestException(
                    $"{service} {failure}, and it may have done what was asked, so it was not asked again.");
            }

            var delay = Delay(response, attempt);
            var last = attempt >= Attempts || waited + delay > TotalWait;

            if (last)
            {
                // A busy answer is handed back for the engine to explain; a failure to connect has no answer.
                return response ?? throw new RenderException(
                    $"{service} {failure} after {attempt} attempt(s). Check the network connection and run again — " +
                    "what was said so far is cached.");
            }

            var why = response is null ? failure : $"is busy (HTTP {(int)response.StatusCode})";

            Console.Error.WriteLine(
                $"speech     {service} {why}, attempt {attempt}/{Attempts} — waiting {delay.TotalSeconds:0} s");

            response?.Dispose();

            waited += delay;

            await wait(delay, cancellationToken);
        }
    }

    /// <summary>
    /// One attempt: the answer — or, when none came, why not, and whether the request may have left
    /// the machine before it failed.
    /// </summary>
    private static async Task<(HttpResponseMessage? Response, string? Failure, bool Sent)> TryOnceAsync(
        HttpClient http, Func<HttpRequestMessage> request, CancellationToken cancellationToken)
    {
        try
        {
            using var message = request();

            message.Headers.UserAgent.Add(Agent);

            return (await http.SendAsync(message, cancellationToken), null, true);
        }
        catch (HttpRequestException ex)
        {
            return (null, $"could not be reached ({ex.HttpRequestError})", !NotSent(ex.HttpRequestError));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, $"did not answer within {http.Timeout.TotalSeconds:0} seconds", true);
        }
    }

    /// <summary>The wait before the next attempt: what the service asks for, or the backoff — never more than <see cref="LongestWait"/>.</summary>
    private static TimeSpan Delay(HttpResponseMessage? response, int attempt)
    {
        var delay = RetryAfter(response) ?? Backoff(attempt);

        return delay > LongestWait ? LongestWait : delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
    }

    /// <summary>
    /// The wait a busy service asks for: <c>Retry-After</c> as seconds or as an HTTP date, which
    /// RFC 9110 allows both. A date already past means "now"; the caller caps the rest.
    /// </summary>
    private static TimeSpan? RetryAfter(HttpResponseMessage? response)
    {
        if (response?.Headers.RetryAfter is not { } header)
            return null;

        if (header.Delta is { } delta)
            return delta;

        return header.Date is { } date ? date - DateTimeOffset.UtcNow : null;
    }

    /// <summary>The wait before the next attempt when the service names none: 5 s, doubling, at most a minute.</summary>
    public static TimeSpan Backoff(int attempt) => TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, attempt - 1)));

    private static bool Retryable(HttpResponseMessage response)
        => response.StatusCode is HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    /// <summary>
    /// An answer that proves the request was not processed: a rate limit, or a service that is down
    /// and says when to come back. A 500, 502, 504 or a bare 503 may come after the work was done.
    /// </summary>
    private static bool NotProcessed(HttpResponseMessage response)
        => response.StatusCode is HttpStatusCode.TooManyRequests
            || (response.StatusCode is HttpStatusCode.ServiceUnavailable && response.Headers.RetryAfter is not null);

    /// <summary>A failure while connecting: the request never left the machine.</summary>
    private static bool NotSent(HttpRequestError error)
        => error is HttpRequestError.NameResolutionError
            or HttpRequestError.ConnectionError
            or HttpRequestError.SecureConnectionError
            or HttpRequestError.ProxyTunnelError;

    /// <summary>
    /// What the service said, short enough for one line. Services put a human message in a field of
    /// their own (<c>error.message</c>, <c>detail.message</c>); that is preferred to the raw body.
    /// </summary>
    public static async Task<string> DetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

        if (body.Length == 0)
            return string.Empty;

        try
        {
            using var document = JsonDocument.Parse(body);

            if (Message(document.RootElement) is { } message)
                return $" It said: {Shorten(message)}";
        }
        catch (JsonException)
        {
            // Not JSON (an HTML error page, plain text): the raw body below is all there is.
        }

        return $" It said: {Shorten(body)}";
    }

    private static string? Message(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var name in (string[])["error", "detail"])
        {
            if (!root.TryGetProperty(name, out var section))
                continue;

            if (section.ValueKind == JsonValueKind.String)
                return section.GetString();

            if (section.ValueKind == JsonValueKind.Object && section.TryGetProperty("message", out var message))
                return message.GetString();
        }

        return root.TryGetProperty("message", out var plain) && plain.ValueKind == JsonValueKind.String
            ? plain.GetString()
            : null;
    }

    private static string Shorten(string text)
    {
        var flat = text.ReplaceLineEndings(" ");

        return flat.Length <= 300 ? flat : flat[..300] + "…";
    }

    /// <summary>Text sent to a service: UTF-8 without a byte order mark.</summary>
    public static StringContent Utf8(string text, string mediaType) => new(text, new UTF8Encoding(false), mediaType);

    /// <summary>A JSON body sent to a service.</summary>
    public static StringContent Json(string json) => Utf8(json, "application/json");

    /// <summary>Writes what came back, and refuses to call nothing a clip.</summary>
    public static async Task WriteAudioAsync(byte[] audio, string outputPath, string service, string voice, CancellationToken cancellationToken)
    {
        // An empty answer cached as a clip is a silent gap in every film made from that cache.
        if (audio.Length == 0)
            throw new RenderException($"{service} answered with no audio for voice '{voice}'.");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);

        await File.WriteAllBytesAsync(outputPath, audio, cancellationToken);
    }
}
