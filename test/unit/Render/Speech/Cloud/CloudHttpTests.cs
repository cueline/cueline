using System.Net;

using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>How the shared HTTP client of the speech engines waits when a service is busy.</summary>
public sealed class CloudHttpTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: RFC 9110 lets Retry-After be a date as well as seconds. Ignoring the date form waited
    /// the default back-off instead of the time the service asked for.
    /// </summary>
    [Fact]
    public async Task Retry_after_as_a_date_is_waited_until_that_moment()
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp()
            .Busy(HttpStatusCode.TooManyRequests, DateTimeOffset.UtcNow.AddSeconds(42))
            .Audio();

        using var response = await CloudHttp.SendAsync(
            http.Client, () => new HttpRequestMessage(HttpMethod.Get, "https://speech.test/"), "Test", FakeHttp.NoWait(waited), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var wait = Assert.Single(waited);

        // The header carries whole seconds, so the wait is a little under the 42 asked for.
        Assert.InRange(wait, TimeSpan.FromSeconds(35), TimeSpan.FromSeconds(42));
    }

    /// <summary>Why: a date already past asks for no wait at all, never a negative one.</summary>
    [Fact]
    public async Task Retry_after_in_the_past_does_not_wait()
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp()
            .Busy(HttpStatusCode.ServiceUnavailable, DateTimeOffset.UtcNow.AddMinutes(-5))
            .Audio();

        using var response = await CloudHttp.SendAsync(
            http.Client, () => new HttpRequestMessage(HttpMethod.Get, "https://speech.test/"), "Test", FakeHttp.NoWait(waited), Ct);

        Assert.Equal(TimeSpan.Zero, Assert.Single(waited));
    }

    /// <summary>Why: the total wait can end the retrying before the attempt limit, so no message may count attempts.</summary>
    [Fact]
    public void The_give_up_wording_names_the_total_wait_not_an_attempt_count()
    {
        Assert.Contains("5 minutes", CloudHttp.GaveUp);
        Assert.DoesNotContain(CloudHttp.Attempts.ToString(System.Globalization.CultureInfo.InvariantCulture), CloudHttp.GaveUp);
    }

    /// <summary>
    /// Why: a request that creates something (a dictionary, a paid clip) may have been done when the
    /// service answers 500. Sending it again would make a second one; the answer goes back to the caller.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task A_non_idempotent_request_is_not_sent_again_after_an_answer_that_may_follow_the_work(HttpStatusCode status)
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp().Answer(status, "{}").Audio();

        using var response = await CloudHttp.SendNonIdempotentAsync(http.Client, Post, "Test", FakeHttp.NoWait(waited), Ct);

        Assert.Equal(status, response.StatusCode);
        Assert.Single(http.Requests);
        Assert.Empty(waited);
    }

    /// <summary>Why: 429 and a 503 with Retry-After say the request was not processed, so it is safe to send again.</summary>
    [Fact]
    public async Task A_non_idempotent_request_is_sent_again_when_the_service_did_not_take_it()
    {
        var http = new FakeHttp()
            .Busy(HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(1))
            .Busy(HttpStatusCode.ServiceUnavailable, TimeSpan.FromSeconds(1))
            .Audio();

        using var response = await CloudHttp.SendNonIdempotentAsync(http.Client, Post, "Test", FakeHttp.NoWait(), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, http.Requests.Count);
    }

    /// <summary>Why: a failure while connecting means the request never left, so sending it again does nothing twice.</summary>
    [Theory]
    [InlineData(HttpRequestError.NameResolutionError)]
    [InlineData(HttpRequestError.ConnectionError)]
    [InlineData(HttpRequestError.SecureConnectionError)]
    public async Task A_non_idempotent_request_is_sent_again_after_a_failure_to_connect(HttpRequestError error)
    {
        var http = new FakeHttp()
            .Fail(new HttpRequestException(error, "no connection"))
            .Audio();

        using var response = await CloudHttp.SendNonIdempotentAsync(http.Client, Post, "Test", FakeHttp.NoWait(), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, http.Requests.Count);
    }

    /// <summary>
    /// Why: a connection lost after the request left may come after the work was done. It is reported
    /// as unconfirmed, so the caller can look before asking again.
    /// </summary>
    [Fact]
    public async Task A_non_idempotent_request_lost_after_sending_is_reported_as_unconfirmed()
    {
        var http = new FakeHttp()
            .Fail(new HttpRequestException(HttpRequestError.ResponseEnded, "connection reset"))
            .Audio();

        await Assert.ThrowsAsync<UnconfirmedRequestException>(
            () => CloudHttp.SendNonIdempotentAsync(http.Client, Post, "Test", FakeHttp.NoWait(), Ct));

        Assert.Single(http.Requests);
    }

    private static HttpRequestMessage Post() => new(HttpMethod.Post, "https://speech.test/") { Content = new StringContent("{}") };
}
