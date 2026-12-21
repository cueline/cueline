using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// How every file Cueline hands between its own processes is written. One place, because each of
/// the rules below was learned once and should not have to be learned again per file.
/// </summary>
internal static class Json
{
    /// <summary>
    /// Shape of these files. The renderer refuses a version it was not built against
    /// rather than guessing — SDK and renderer ship as a pair, so a mismatch is a broken install,
    /// not something to negotiate.
    /// </summary>
    public const string FormatVersion = "0.1";

    private static readonly JsonSerializerOptions Format = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

        // These files carry prose in whatever languages a project ships. Escaping every non-ASCII
        // letter would turn the one artifact people open when a film sounds wrong into a wall of
        // ł — and nothing here is ever embedded in a page, so the strict escaping that
        // protects HTML buys nothing.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Renders a document without touching the disk.</summary>
    public static string ToText<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, Format);

        // Line endings are forced to "\n" so the same story produces the same bytes on every
        // machine. Expectations recorded on one operating system are compared against runs on
        // another, and a file differing only by carriage returns would fail every comparison.
        return json.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>Reads a document back, for the process on the other side of the handoff.</summary>
    public static T Read<T>(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"'{path}' is not there.", path);

        // A steps.json or voice.json left by an older run may name a language in another case.
        return DocumentLanguages.Of(JsonSerializer.Deserialize<T>(File.ReadAllText(path), Format)
            ?? throw new InvalidOperationException($"'{path}' is empty."));
    }

    /// <summary>Writes a document into a folder and returns the path it landed at.</summary>
    public static string Write<T>(T value, string directory, string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, fileName);

        // Written beside it and moved into place, so a reader in the other process never finds half
        // a file, and a run killed mid-write leaves the previous document whole.
        var written = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            // UTF-8 with no byte order mark, always. A mark at the head of a file that later feeds
            // a speech request comes back as a bare 400 from the other side of the world, hours later,
            // with nothing in it that says why.
            File.WriteAllText(written, ToText(value), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            MoveIntoPlace(written, path);
        }
        finally
        {
            File.Delete(written);
        }

        return path;
    }

    /// <summary>How many times a file is moved into place before the failure is thrown.</summary>
    private const int MoveAttempts = 5;

    /// <summary>How long to wait between two attempts.</summary>
    private const int MoveRetryMs = 50;

    /// <summary>
    /// Moves <paramref name="written"/> over <paramref name="path"/>. On Windows a file another process
    /// has just opened — a virus scanner looking at the earlier document, a reader that has not let go
    /// yet — refuses to be replaced for a moment, so the move is tried a few times before it fails.
    /// </summary>
    private static void MoveIntoPlace(string written, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(written, path, overwrite: true);

                return;
            }
            catch (Exception ex) when (attempt < MoveAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(MoveRetryMs);
            }
        }
    }
}
