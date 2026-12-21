using System.IO.Pipelines;
using System.Text.Json;

using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Cueline.Tests;

/// <summary>
/// A <c>cueline mcp</c> server and the SDK's own client, talking in memory — the protocol exactly as a
/// real client speaks it, with no process and no standard streams. Linked into the browser tests too.
/// </summary>
internal sealed class McpHarness : IAsyncDisposable
{
    private readonly CancellationTokenSource stop;
    private readonly McpServer server;
    private readonly Task running;

    private McpHarness(CancellationTokenSource stop, McpServer server, Task running, McpClient client)
    {
        this.stop = stop;
        this.server = server;
        this.running = running;
        Client = client;
    }

    /// <summary>The client, connected and initialised.</summary>
    public McpClient Client { get; }

    /// <summary>Serves the options and connects a client to them.</summary>
    public static async Task<McpHarness> StartAsync(McpServerOptions options)
    {
        var toServer = new Pipe();
        var toClient = new Pipe();

        var server = McpServer.Create(
            new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream(), "cueline"), options);

        var stop = new CancellationTokenSource();
        var running = server.RunAsync(stop.Token);

        var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

        return new McpHarness(stop, server, running, client);
    }

    /// <summary>Calls a tool and returns its result, error or not.</summary>
    public async Task<CallToolResult> CallAsync(
        string tool, Dictionary<string, object?>? arguments = null, IProgress<ProgressNotificationValue>? progress = null)
        => await Client.CallToolAsync(tool, arguments ?? [], progress, cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>The text a result carries.</summary>
    public static string Text(CallToolResult result)
        => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(t => t.Text));

    /// <summary>A successful result's JSON.</summary>
    public static JsonElement Json(CallToolResult result)
    {
        Assert.False(result.IsError == true, Text(result));

        using var document = JsonDocument.Parse(Text(result));

        return document.RootElement.Clone();
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await stop.CancelAsync();
        await server.DisposeAsync();

        try
        {
            await running;
        }
        catch (OperationCanceledException)
        {
        }

        stop.Dispose();
    }
}
