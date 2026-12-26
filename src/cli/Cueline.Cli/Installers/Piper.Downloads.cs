using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;

namespace Cueline.Cli.Installers;

internal static partial class Piper
{
    private static async Task<JsonDocument> JsonAsync(HttpClient http, string url, CancellationToken cancellationToken)
    {
        using var response = await VerifiedDownload.GetAsync(http, url, cancellationToken);

        try
        {
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception ex) when (ex is JsonException or IOException or HttpRequestException)
        {
            throw new CuelineException($"{url} did not answer with readable JSON ({ex.Message}); nothing was downloaded.");
        }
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
