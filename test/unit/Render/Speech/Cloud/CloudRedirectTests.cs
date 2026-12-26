using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>Which of the speech clients follows a redirect, asked of a server on this machine.</summary>
public sealed class CloudRedirectTests
{
    /// <summary>
    /// Why: a speech request carries a key and the narration, which must not follow a service elsewhere.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_speech_client_does_not_follow_a_redirect()
        => Assert.Equal(HttpStatusCode.Redirect, await GetAsync(CloudHttp.Shared));

    /// <summary>
    /// Why: the index of Piper's voices is a public file served by redirecting.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_piper_voice_index_client_follows_a_redirect()
    {
        var client = (HttpClient)typeof(PiperVoices)
            .GetField("_http", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(new PiperVoices())!;

        Assert.Equal(HttpStatusCode.OK, await GetAsync(client));
    }

    private static async Task<HttpStatusCode> GetAsync(HttpClient client)
    {
        var ct = TestContext.Current.CancellationToken;
        using var server = new TcpListener(IPAddress.Loopback, 0);

        server.Start();

        var address = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}";
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var serving = ServeAsync(server, address, stop.Token);

        using var response = await client.GetAsync(new Uri($"{address}/from"), ct);

        await stop.CancelAsync();
        await serving;

        return response.StatusCode;
    }

    private static async Task ServeAsync(TcpListener server, string address, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                using var connection = await server.AcceptTcpClientAsync(ct);
                var stream = connection.GetStream();
                var buffer = new byte[4096];
                var read = await stream.ReadAsync(buffer, ct);
                var answer = Encoding.ASCII.GetString(buffer, 0, read).StartsWith("GET /from", StringComparison.Ordinal)
                    ? $"302 Found\r\nLocation: {address}/to"
                    : "200 OK";

                await stream.WriteAsync(
                    Encoding.ASCII.GetBytes($"HTTP/1.1 {answer}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), ct);
            }
        }
        catch (OperationCanceledException)
        {
            // The answer is in.
        }
    }
}
