using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cueline.Cli.Installers;

internal static partial class Piper
{
    private static async Task<JsonDocument> JsonAsync(HttpClient http, string url, CancellationToken cancellationToken)
    {
        using var response = await GetAsync(http, url, cancellationToken);

        try
        {
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception ex) when (ex is JsonException or IOException or HttpRequestException)
        {
            throw new CuelineException($"{url} did not answer with readable JSON ({ex.Message}); nothing was downloaded.");
        }
    }

    /// <summary>A GET over HTTPS that also ended on HTTPS, after any redirect, or a clear refusal.</summary>
    private static async Task<HttpResponseMessage> GetAsync(HttpClient http, string url, CancellationToken cancellationToken)
    {
        if (!url.StartsWith("https://", StringComparison.Ordinal))
            throw new CuelineException($"Refusing to download over anything but HTTPS: {url}");

        HttpResponseMessage response;

        try
        {
            response = await http.GetAsync(new Uri(url), HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new CuelineException($"{url} could not be reached ({ex.Message}). Nothing was installed.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CuelineException($"{url} did not answer in time. Nothing was installed; try again.");
        }

        if (response.RequestMessage?.RequestUri is { } landed && landed.Scheme != Uri.UriSchemeHttps)
        {
            response.Dispose();

            throw new CuelineException($"{url} redirected to something that is not HTTPS; nothing was downloaded.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;

            response.Dispose();

            throw new CuelineException($"{url} answered HTTP {status}; nothing was installed.");
        }

        return response;
    }

    /// <summary>
    /// Downloads a file and checks it as it arrives. A file that does not match is deleted before
    /// this throws: nothing half-checked is ever left where it could be taken for the real thing.
    /// </summary>
    internal static async Task DownloadAsync(
        HttpClient http, string url, string path, string hash, string algorithm, long? size, CancellationToken cancellationToken)
    {
        if (algorithm is not ("sha256" or "git-sha1"))
            throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "sha256 or git-sha1");

        using var response = await GetAsync(http, url, cancellationToken);

        long length = 0;

        try
        {
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = File.Create(path);

            await source.CopyToAsync(target, cancellationToken);
            length = target.Length;
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // A connection dropped halfway: what arrived is not the file, and is not kept.
            throw Mismatch(path, url, $"the download broke off ({ex.Message})");
        }

        if (size is { } expected && length != expected)
            throw Mismatch(path, url, $"{length} bytes arrived, {expected} expected");

        var got = await HashAsync(path, algorithm, cancellationToken);

        if (!string.Equals(got, hash, StringComparison.OrdinalIgnoreCase))
            throw Mismatch(path, url, $"its {(algorithm == "sha256" ? "SHA-256" : "git SHA-1")} is {got}, {hash} expected");
    }

    /// <summary>
    /// A file's SHA-256, or git's id of it: the SHA-1 of <c>blob &lt;length&gt;\0</c> followed by the
    /// file, which is what Hugging Face lists for a file it keeps in git rather than in LFS.
    /// </summary>
    internal static async Task<string> HashAsync(string path, string algorithm, CancellationToken cancellationToken)
    {
        using var hasher = IncrementalHash.CreateHash(algorithm == "sha256" ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA1);

        if (algorithm == "git-sha1")
            hasher.AppendData(Encoding.ASCII.GetBytes($"blob {new FileInfo(path).Length}\0"));

        await using var file = File.OpenRead(path);
        var buffer = new byte[81920];
        int read;

        while ((read = await file.ReadAsync(buffer, cancellationToken)) > 0)
            hasher.AppendData(buffer, 0, read);

        return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
    }

    private static CuelineException Mismatch(string path, string url, string why)
    {
        if (File.Exists(path))
            File.Delete(path);

        return new CuelineException(
            $"The file downloaded from {url} is not the one expected: {why}. It was deleted and nothing was installed. " +
            "Try again; if it keeps happening, the file on the server has changed — please report it.");
    }

    /// <summary>Unpacks a release archive: a .zip on Windows, a .tar.gz elsewhere. Both refuse entries that point outside the folder.</summary>
    private static async Task UnpackAsync(string archive, string asset, string folder, CancellationToken cancellationToken)
    {
        if (asset.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ZipFile.ExtractToDirectory(archive, folder);

            return;
        }

        await using var file = File.OpenRead(archive);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);

        await TarFile.ExtractToDirectoryAsync(gzip, folder, overwriteFiles: false, cancellationToken);
    }
}
