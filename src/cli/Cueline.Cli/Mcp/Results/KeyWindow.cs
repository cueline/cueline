using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Cueline.Cli.Mcp;

/// <summary>
/// A page on this computer where a person pastes a key, so it reaches the key store without passing
/// through the chat.
/// <para>
/// Why a page and not the chat: whatever is typed to an agent is kept in the conversation and sent to
/// the model. A key typed into this page goes from the browser to this process over the loopback, and
/// from here into the <c>dotnet user-secrets</c> store Cueline reads (see
/// <see cref="Cueline.Render.Speech.SpeechSecrets"/>). The agent is told which settings were saved,
/// never what they say.
/// </para>
/// <para>
/// The page answers only on <c>localhost</c>, only under a path that carries a random token made for
/// this one window, and only until it is sent once or the time runs out.
/// </para>
/// <para>
/// Why a small server of its own and not <c>HttpListener</c>: outside Windows the managed
/// <c>HttpListener</c> now and then never hands over a sent form, so the window waited until the time
/// ran out and the key was lost. The page needs only a GET and one form, each answered once on a
/// connection that is then closed, which a few lines over a <see cref="TcpListener"/> do reliably.
/// </para>
/// </summary>
internal static class KeyWindow
{
    /// <summary>The most a sent form may weigh: a few keys, never more.</summary>
    private const int FormLimit = 16 * 1024;

    /// <summary>What a form heavier than <see cref="FormLimit"/> is answered with.</summary>
    private const int TooLarge = (int)HttpStatusCode.RequestEntityTooLarge;

    /// <summary>What the page says when a form is heavier than <see cref="FormLimit"/>.</summary>
    private const string TooLargeError = "What was sent is longer than any key; nothing was saved.";

    /// <summary>The most a request's first line and headers together may weigh.</summary>
    private const int HeadLimit = 16 * 1024;

    /// <summary>The most read and thrown away after an answer, so the answer is not cut off.</summary>
    private const int DrainLimit = 1024 * 1024;

    /// <summary>The most connections read at once.</summary>
    private const int ReadingLimit = 32;

    /// <summary>How long one connection may take to send its request: a stalled one is closed.</summary>
    private static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(60);

    /// <summary>How long writing one answer may take.</summary>
    private static readonly TimeSpan WriteLimit = TimeSpan.FromSeconds(10);

    /// <summary>How long a connection is kept after its answer, for the browser to finish sending.</summary>
    private static readonly TimeSpan LingerLimit = TimeSpan.FromSeconds(5);

    /// <summary>Opens an address for the person: their browser, or a test's own client.</summary>
    public delegate void Opener(string address);

    /// <summary>Opens an address, or a file, the way the system opens it for the person.</summary>
    public static void OpenInBrowser(string address)
        => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose();

    /// <summary>One setting the page asks for.</summary>
    /// <param name="Name">The setting's name in the store, e.g. <c>CUELINE_AZURE_SPEECH_KEY</c>.</param>
    /// <param name="Label">What the person is shown above the field.</param>
    /// <param name="Hidden">Whether what is typed is hidden, as a password is.</param>
    /// <param name="Default">What the field holds to begin with, or <c>null</c>.</param>
    public sealed record Field(string Name, string Label, bool Hidden, string? Default = null);

    /// <summary>
    /// Shows the page, waits until it is sent, and saves what it says into <paramref name="store"/>.
    /// </summary>
    /// <param name="title">The page's heading.</param>
    /// <param name="help">Where the key comes from, one line each.</param>
    /// <param name="fields">What to ask for.</param>
    /// <param name="store">The <c>secrets.json</c> file to save into; made when it is not there.</param>
    /// <param name="open">How the page is opened.</param>
    /// <param name="timeout">How long to wait for the person.</param>
    /// <param name="cancellation">Stops the wait.</param>
    /// <returns>The names saved, or an empty list when the time ran out.</returns>
    public static async Task<IReadOnlyList<string>> AskAsync(
        string title, IReadOnlyList<string> help, IReadOnlyList<Field> fields, string store, Opener open,
        TimeSpan timeout, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(open);

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var listeners = Listen();
        var port = ((IPEndPoint)listeners[0].LocalEndpoint).Port;
        var prefix = $"http://localhost:{port}/{token}/";

        // Only a request addressed to localhost is answered: a page elsewhere that points a name of its
        // own at this computer (DNS rebinding) sends that name, not localhost.
        var host = $"localhost:{port}";

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        waiting.CancelAfter(timeout);

        // Connections are read side by side, so a browser's idle spare connection never holds up the
        // one that carries the form; their requests are then answered one at a time, in the order read.
        var requests = Channel.CreateUnbounded<Request>();
        using var stop = new CancellationTokenSource();
        var accepting = listeners.Select(l => AcceptAsync(l, requests.Writer, stop.Token)).ToArray();

        try
        {
            open(prefix);

            string? error = null;

            while (true)
            {
                Request request;

                try
                {
                    request = await requests.Reader.ReadAsync(waiting.Token);
                }
                catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
                {
                    return [];
                }

                if (!string.Equals(request.Host, host, StringComparison.OrdinalIgnoreCase))
                {
                    await RespondAsync(request, (int)HttpStatusCode.BadRequest, html: null);
                    continue;
                }

                if (!string.Equals(request.Path.TrimEnd('/'), "/" + token, StringComparison.Ordinal))
                {
                    await RespondAsync(request, (int)HttpStatusCode.NotFound, html: null);
                    continue;
                }

                if (request.Method == "POST")
                {
                    // Never cut to size and saved: a key missing its end would be stored as if it were whole.
                    // A form sent in chunks says no length up front, so it is also measured as it is read.
                    if (request.Form is not { } sent)
                    {
                        error = TooLargeError;
                        await RespondAsync(request, TooLarge, Page(title, help, fields, done: false, error));

                        continue;
                    }

                    var values = fields.ToDictionary(f => f.Name, f => sent.GetValueOrDefault(f.Name)?.Trim() ?? string.Empty, StringComparer.Ordinal);

                    if (sent.Count == 0 || values.Values.Any(string.IsNullOrEmpty))
                    {
                        error = "Every field has to be filled in.";
                    }
                    else
                    {
                        try
                        {
                            Save(store, values);
                        }
                        catch (Exception ex)
                        {
                            // The browser is told before the caller is, or the page would load for ever.
                            // The reason is chosen here: an exception's message may quote the store, keys and all.
                            var reason = ex switch
                            {
                                JsonException => "the secrets file is not valid JSON",
                                UnauthorizedAccessException => "access to the secrets file was denied",
                                IOException => "the secrets file could not be read or written",
                                _ => "unexpected error",
                            };

                            await RespondAsync(request, (int)HttpStatusCode.InternalServerError,
                                "<!DOCTYPE html><html><head><meta charset=\"utf-8\"></head><body>" +
                                $"<p>The key could not be saved: {reason}. Close this page and check the terminal.</p></body></html>");

                            throw;
                        }

                        // The keys are saved; a tab closed before it was told so changes nothing.
                        await RespondAsync(request, (int)HttpStatusCode.OK, Page(title, help, fields, done: true, error: null));

                        return [.. values.Keys];
                    }
                }

                await RespondAsync(request, (int)HttpStatusCode.OK, Page(title, help, fields, done: false, error));
            }
        }
        finally
        {
            await stop.CancelAsync();

            foreach (var listener in listeners)
                listener.Dispose();

            await Task.WhenAll(accepting);
            requests.Writer.TryComplete();

            while (requests.Reader.TryRead(out var left))
                left.Dispose();
        }
    }

    /// <summary>
    /// Adds <paramref name="values"/> to a <c>secrets.json</c>, keeping what else is in it, as
    /// <c>dotnet user-secrets set</c> would.
    /// </summary>
    internal static void Save(string store, IReadOnlyDictionary<string, string> values)
    {
        var secrets = File.Exists(store) && JsonNode.Parse(File.ReadAllText(store)) is JsonObject read ? read : [];

        foreach (var (name, value) in values)
            secrets[name] = value;

        var folder = Path.GetDirectoryName(store)!;

        // Keys are for this account alone: on Linux and macOS the folder and the file are made
        // readable by nobody else. Windows already keeps a profile's folders to their owner.
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // Written beside the store and moved over it, so a run stopped halfway never leaves the
        // keys of every project cut short.
        var written = $"{store}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };

        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        try
        {
            using (var file = new StreamWriter(written, new UTF8Encoding(false), options))
                file.Write(secrets.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            File.Move(written, store, overwrite: true);
        }
        finally
        {
            if (File.Exists(written))
                File.Delete(written);
        }
    }

    /// <summary>One request read from a connection, which stays open for its answer.</summary>
    /// <param name="Client">The connection.</param>
    /// <param name="Method">The request's method, e.g. <c>GET</c>.</param>
    /// <param name="Path">The path asked for, without the query.</param>
    /// <param name="Host">The <c>Host</c> header, or <c>null</c> when there is none.</param>
    /// <param name="Form">The fields sent, or <c>null</c> when they weigh more than <see cref="FormLimit"/>.</param>
    private sealed record Request(TcpClient Client, string Method, string Path, string? Host, Dictionary<string, string>? Form) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    /// <summary>
    /// Listens on the loopback, IPv4 and, where the system has it, IPv6 on the same port: a browser
    /// may try <c>localhost</c> as either, and must never find another program on the other one.
    /// </summary>
    private static TcpListener[] Listen()
    {
        for (var attempt = 0; ; attempt++)
        {
            var v4 = Start(IPAddress.Loopback, 0);

            if (!Socket.OSSupportsIPv6)
                return [v4];

            try
            {
                return [v4, Start(IPAddress.IPv6Loopback, ((IPEndPoint)v4.LocalEndpoint).Port)];
            }
            catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AddressFamilyNotSupported or SocketError.AddressNotAvailable)
            {
                // No IPv6 loopback on this system: browsers then use IPv4 alone.
                return [v4];
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse && attempt < 10)
            {
                // Another program has this port on IPv6: it must never get the page's address, so
                // another port is tried rather than IPv4 alone.
                v4.Dispose();
            }
            catch
            {
                v4.Dispose();
                throw;
            }
        }

        static TcpListener Start(IPAddress address, int port)
        {
            var listener = new TcpListener(address, port);

            try
            {
                // On Windows another program could otherwise bind the same port and take requests.
                if (OperatingSystem.IsWindows())
                    listener.ExclusiveAddressUse = true;

                listener.Start();

                return listener;
            }
            catch
            {
                listener.Dispose();
                throw;
            }
        }
    }

    /// <summary>Takes connections until <paramref name="stop"/>, reading each one's request on its own.</summary>
    private static async Task AcceptAsync(TcpListener listener, ChannelWriter<Request> requests, CancellationToken stop)
    {
        var reading = new List<Task>();

        // Only so many connections are read at once: more wait until one is done.
        using var room = new SemaphoreSlim(ReadingLimit);

        while (true)
        {
            TcpClient client;

            try
            {
                await room.WaitAsync(stop);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                client = await listener.AcceptTcpClientAsync(stop);
            }
            catch (SocketException) when (!stop.IsCancellationRequested)
            {
                room.Release();

                // A failure that repeats must not spin.
                try
                {
                    await Task.Delay(100, stop);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                break;
            }

            reading.RemoveAll(t => t.IsCompleted);
            reading.Add(ReadAsync(client, requests, room, stop));
        }

        await Task.WhenAll(reading);
    }

    /// <summary>
    /// Reads one request and hands it over; a connection that stalls or speaks nonsense is closed.
    /// Never throws: one connection's failure is never another's.
    /// </summary>
    private static async Task ReadAsync(TcpClient client, ChannelWriter<Request> requests, SemaphoreSlim room, CancellationToken stop)
    {
        var handed = false;

        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(ReadLimit);

            handed = requests.TryWrite(await ReadRequestAsync(client, limit.Token));
        }
#pragma warning disable CA1031 // Whatever went wrong, it ends this connection only.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Nothing to answer: the connection is closed below.
        }
        finally
        {
            room.Release();
        }

        if (!handed)
            client.Dispose();
    }

    /// <summary>Reads a request's first line, headers and body (by its length, or in chunks).</summary>
    /// <exception cref="IOException">The connection ended early, or what came is not HTTP/1.x.</exception>
    private static async Task<Request> ReadRequestAsync(TcpClient client, CancellationToken cancellation)
    {
        var reader = new Reader(client.GetStream());
        var head = new List<string>();

        for (var weight = 0; ;)
        {
            var line = await reader.ReadLineAsync(HeadLimit - weight, cancellation);
            weight += line.Length + 2;

            if (line.Length > 0)
                head.Add(line);
            else if (head.Count > 0)
                break;
        }

        var first = head[0].Split(' ');

        if (first.Length != 3 || !first[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
            throw new IOException("Not an HTTP/1.x request.");

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in head.Skip(1))
        {
            var at = line.IndexOf(':', StringComparison.Ordinal);

            // A header said twice could be read one way here and another way by whatever sent it.
            if (at <= 0 || !headers.TryAdd(line[..at].Trim(), line[(at + 1)..].Trim()))
                throw new IOException("A header is malformed or repeated.");
        }

        byte[]? body;

        if (headers.TryGetValue("Transfer-Encoding", out var encoding))
        {
            if (!encoding.Equals("chunked", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("Content-Length"))
                throw new IOException("Only a body in chunks or of a stated length is read.");

            body = await reader.ReadChunkedAsync(FormLimit, cancellation);
        }
        else if (headers.TryGetValue("Content-Length", out var length))
        {
            if (!long.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                throw new IOException("The length is not a number.");

            if (count > DrainLimit)
            {
                body = null;
            }
            else
            {
                // A body too heavy is still read and thrown away, so the browser has finished sending
                // when it is answered.
                body = await reader.ReadExactlyAsync((int)count, cancellation);
                body = count > FormLimit ? null : body;
            }
        }
        else
        {
            body = [];
        }

        return new Request(client, first[0], first[1].Split('?', 2)[0], headers.GetValueOrDefault("Host"), body is null ? null : ParseForm(body));
    }

    /// <summary>The fields of a form sent as <c>application/x-www-form-urlencoded</c>.</summary>
    private static Dictionary<string, string> ParseForm(byte[] body)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in Encoding.UTF8.GetString(body).Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = pair.IndexOf('=', StringComparison.Ordinal);

            if (at > 0)
                form[WebUtility.UrlDecode(pair[..at])] = WebUtility.UrlDecode(pair[(at + 1)..]);
        }

        return form;
    }

    /// <summary>
    /// Answers <paramref name="request"/> and closes its connection. Never throws: a browser gone before
    /// it is answered changes nothing here.
    /// </summary>
    private static async Task RespondAsync(Request request, int status, string? html)
    {
        var body = html is null ? [] : Encoding.UTF8.GetBytes(html);
        var reason = status switch
        {
            200 => "OK",
            400 => "Bad Request",
            404 => "Not Found",
            500 => "Internal Server Error",
            _ => "Content Too Large",
        };

        var head = string.Create(CultureInfo.InvariantCulture,
            $"HTTP/1.1 {status} {reason}\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\n" +
            $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n");

        try
        {
            using var limit = new CancellationTokenSource(WriteLimit);
            var stream = request.Client.GetStream();

            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), limit.Token);
            await stream.WriteAsync(body, limit.Token);
            request.Client.Client.Shutdown(SocketShutdown.Send);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            request.Dispose();

            return;
        }

        // Closing at once while the browser still sends (a form too large to read) would reset the
        // connection and lose the answer: what is left is read and thrown away first, in the background.
        _ = LingerAsync(request);
    }

    /// <summary>Reads and throws away what the browser still sends, for a while, then closes.</summary>
    private static async Task LingerAsync(Request request)
    {
        using (request)
        {
            try
            {
                using var limit = new CancellationTokenSource(LingerLimit);
                var stream = request.Client.GetStream();
                var sink = new byte[4096];

                for (var drained = 0; drained < DrainLimit;)
                {
                    var read = await stream.ReadAsync(sink, limit.Token);

                    if (read == 0)
                        break;

                    drained += read;
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
            {
                // Closed either way.
            }
        }
    }

    /// <summary>Reads a connection's bytes as lines and blocks, through a buffer of its own.</summary>
    private sealed class Reader(Stream stream)
    {
        private readonly byte[] _buffer = new byte[4096];
        private int _at;
        private int _end;

        /// <summary>A line ended by LF (a CR before it dropped), read as Latin-1.</summary>
        public async Task<string> ReadLineAsync(int limit, CancellationToken cancellation)
        {
            var line = new StringBuilder();

            while (true)
            {
                if (_at == _end)
                {
                    _at = 0;
                    _end = await stream.ReadAsync(_buffer, cancellation);

                    if (_end == 0)
                        throw new EndOfStreamException();
                }

                var next = _buffer[_at++];

                if (next == '\n')
                    return line.Length > 0 && line[^1] == '\r' ? line.ToString(0, line.Length - 1) : line.ToString();

                if (line.Length >= limit)
                    throw new IOException("A line is too long.");

                line.Append((char)next);
            }
        }

        /// <summary>Exactly <paramref name="count"/> bytes.</summary>
        public async Task<byte[]> ReadExactlyAsync(int count, CancellationToken cancellation)
        {
            var bytes = new byte[count];
            var buffered = Math.Min(count, _end - _at);

            Array.Copy(_buffer, _at, bytes, 0, buffered);
            _at += buffered;
            await stream.ReadExactlyAsync(bytes.AsMemory(buffered), cancellation);

            return bytes;
        }

        /// <summary>
        /// A body sent in chunks, or <c>null</c> when it weighs more than <paramref name="limit"/>. Such a
        /// body is still read to its end (up to <see cref="DrainLimit"/>) and thrown away, so the browser
        /// has finished sending when it is answered.
        /// </summary>
        public async Task<byte[]?> ReadChunkedAsync(int limit, CancellationToken cancellation)
        {
            using var body = new MemoryStream();
            var total = 0L;

            while (true)
            {
                var size = (await ReadLineAsync(256, cancellation)).Split(';', 2)[0].Trim();

                if (!long.TryParse(size, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var count) || count < 0)
                    throw new IOException("A chunk's size is not a number.");

                if (count == 0)
                {
                    while ((await ReadLineAsync(HeadLimit, cancellation)).Length > 0)
                    {
                        // Trailers are not used.
                    }

                    return total > limit ? null : body.ToArray();
                }

                // Compared before adding, so no size, however large, can overflow the count.
                if (count > DrainLimit - total)
                    return null;

                total += count;

                var chunk = await ReadExactlyAsync((int)count, cancellation);

                if (total <= limit)
                    body.Write(chunk);

                if ((await ReadLineAsync(1, cancellation)).Length != 0)
                    throw new IOException("A chunk is longer than it said.");
            }
        }
    }

    /// <summary>The page: the form, or the word that it is saved.</summary>
    internal static string Page(string title, IReadOnlyList<string> help, IReadOnlyList<Field> fields, bool done, string? error)
    {
        static string E(string text) => HtmlEncoder.Default.Encode(text);

        var body = new StringBuilder();

        if (done)
        {
            body.Append("<p class=\"done\">Saved on this computer. You can close this window and go back to the conversation.</p>");
        }
        else
        {
            body.Append("<ol>").Append(string.Concat(help.Select(h => $"<li>{E(h)}</li>"))).Append("</ol>");

            if (error is not null)
                body.Append(CultureInfo.InvariantCulture, $"<p class=\"error\">{E(error)}</p>");

            body.Append("<form method=\"post\">");

            foreach (var field in fields)
            {
                body.Append(CultureInfo.InvariantCulture, $"<label>{E(field.Label)}<input name=\"{E(field.Name)}\" type=\"{(field.Hidden ? "password" : "text")}\" " +
                    $"value=\"{E(field.Default ?? string.Empty)}\" autocomplete=\"off\" spellcheck=\"false\" required></label>");
            }

            body.Append("<button type=\"submit\">Save</button></form>")
                .Append("<p class=\"note\">What you type here stays on this computer: it is not sent to the chat.</p>");
        }

        return $$"""
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"><title>{{E(title)}}</title>
            <style>
            body { font-family: system-ui, sans-serif; max-width: 34rem; margin: 3rem auto; padding: 0 1rem; color: #1d1d1f; }
            h1 { font-size: 1.5rem; } li { margin: .3rem 0; }
            label { display: block; margin: 1rem 0; font-weight: 600; }
            input { display: block; width: 100%; box-sizing: border-box; margin-top: .4rem; padding: .6rem; font-size: 1rem; }
            button { padding: .7rem 1.6rem; font-size: 1rem; background: #0a66ff; color: #fff; border: 0; border-radius: .4rem; cursor: pointer; }
            .error { color: #c62828; } .done { font-size: 1.2rem; color: #1b7f3b; } .note { color: #666; font-size: .9rem; }
            </style></head>
            <body><h1>{{E(title)}}</h1>{{body}}</body></html>
            """;
    }
}
