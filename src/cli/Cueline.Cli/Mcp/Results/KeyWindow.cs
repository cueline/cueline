using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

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
/// </summary>
internal static class KeyWindow
{
    /// <summary>The most a sent form may weigh: a few keys, never more.</summary>
    private const int FormLimit = 16 * 1024;

    /// <summary>What a form heavier than <see cref="FormLimit"/> is answered with.</summary>
    private const int TooLarge = (int)HttpStatusCode.RequestEntityTooLarge;

    /// <summary>What the page says when a form is heavier than <see cref="FormLimit"/>.</summary>
    private const string TooLargeError = "What was sent is longer than any key; nothing was saved.";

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
        var prefix = $"http://localhost:{FreePort()}/{token}/";

        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        waiting.CancelAfter(timeout);

        open(prefix);

        string? error = null;

        while (true)
        {
            HttpListenerContext context;

            try
            {
                context = await listener.GetContextAsync().WaitAsync(waiting.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                return [];
            }

            using var response = context.Response;
            var path = context.Request.Url?.AbsolutePath ?? string.Empty;

            if (!string.Equals(path.TrimEnd('/'), "/" + token, StringComparison.Ordinal))
            {
                response.StatusCode = 404;
                continue;
            }

            if (context.Request.HttpMethod == "POST")
            {
                // Never cut to size and saved: a key missing its end would be stored as if it were whole.
                // A form sent in chunks says no length up front, so it is also measured as it is read.
                var sent = context.Request.ContentLength64 > FormLimit
                    ? null
                    : await ReadFormAsync(context.Request, waiting.Token);

                if (sent is null)
                {
                    error = TooLargeError;
                    response.StatusCode = TooLarge;
                    await WriteAsync(response, Page(title, help, fields, done: false, error), waiting.Token);

                    continue;
                }

                var values = fields.ToDictionary(f => f.Name, f => sent.GetValueOrDefault(f.Name)?.Trim() ?? string.Empty, StringComparer.Ordinal);

                if (sent.Count == 0 || values.Values.Any(string.IsNullOrEmpty))
                {
                    error = "Every field has to be filled in.";
                }
                else
                {
                    Save(store, values);

                    try
                    {
                        await WriteAsync(response, Page(title, help, fields, done: true, error: null), waiting.Token);
                    }
                    catch (Exception ex) when (ex is HttpListenerException or IOException or OperationCanceledException)
                    {
                        // The keys are saved; a tab closed before it was told so changes nothing.
                    }

                    return [.. values.Keys];
                }
            }

            await WriteAsync(response, Page(title, help, fields, done: false, error), waiting.Token);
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

    /// <summary>The fields of a sent form, or <c>null</c> when it is heavier than <see cref="FormLimit"/>.</summary>
    private static async Task<Dictionary<string, string>?> ReadFormAsync(HttpListenerRequest request, CancellationToken cancellation)
    {
        // One more than the limit: reading it means there was more than a form may hold.
        var buffer = new char[FormLimit + 1];
        using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
        var read = await reader.ReadBlockAsync(buffer.AsMemory(), cancellation);

        if (read > FormLimit)
            return null;

        var form = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in new string(buffer, 0, read).Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = pair.IndexOf('=', StringComparison.Ordinal);

            if (at > 0)
                form[WebUtility.UrlDecode(pair[..at])] = WebUtility.UrlDecode(pair[(at + 1)..]);
        }

        return form;
    }

    private static async Task WriteAsync(HttpListenerResponse response, string html, CancellationToken cancellation)
    {
        var bytes = Encoding.UTF8.GetBytes(html);

        response.ContentType = "text/html; charset=utf-8";
        response.Headers["Cache-Control"] = "no-store";
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes, cancellation);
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

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();

        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
