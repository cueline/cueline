using System.Globalization;
using System.Text.Json;

using Cueline.Artifacts;

namespace Cueline.Render.Speech;

/// <summary>
/// Everything that has ever been said, kept so it is never paid for twice.
/// <para>
/// A project keeps it in <c>.cueline/cache/speech</c>; <c>cacheDirectory</c> in <c>cueline.json</c>
/// puts it somewhere the whole team shares. A project with a dozen films in two languages holds
/// several hundred sentences; rewriting one of them should cost one sentence, and a second machine
/// joining the project should cost nothing at all.
/// </para>
/// <para>
/// Entries are never invalidated. They do not have to be: the key covers the words, the engine, the
/// voice and the language, so anything that would sound different is simply a different entry, and
/// the old one stays put in case the change is reverted. What does happen is that an entry nobody
/// has used for <c>cache.retentionDays</c> is pruned — which is why every use marks it as used.
/// </para>
/// </summary>
internal sealed class SpeechCache
{
    private readonly string _directory;

    /// <summary>A cache kept in <paramref name="directory"/>.</summary>
    public SpeechCache(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        _directory = directory;
    }

    /// <summary>Where this cache keeps its clips.</summary>
    public string Folder => _directory;

    /// <summary>The clip for a key, if it has ever been said.</summary>
    public CachedClip? Find(string key, string extension)
    {
        if (Read(_directory, key, extension) is not { } clip)
            return null;

        Touch(clip.Path, LengthPath(_directory, key));

        return clip;
    }

    /// <summary>Takes a freshly spoken file into the cache and returns where it now lives.</summary>
    public CachedClip Add(string key, string extension, string sourcePath, int ms)
    {
        Directory.CreateDirectory(_directory);

        var audio = AudioPath(_directory, key, extension);

        // Each file is written beside its place and moved there, the length last: a cache shared by
        // two runs never shows one of them a clip the other is still writing, and the length is what
        // marks a clip as whole.
        Replace(audio, part => File.Copy(sourcePath, part));
        Replace(LengthPath(_directory, key), part => File.WriteAllText(part, ms.ToString(CultureInfo.InvariantCulture)));

        // A copy keeps its source's date: an old source would arrive looking as old as it was, and the
        // next pruning would delete it the moment it was saved.
        Touch(audio, LengthPath(_directory, key));

        return new CachedClip(audio, ms);
    }

    /// <summary>
    /// When each word of a clip is said, if that was asked for and the engine could tell when the clip
    /// was made. A clip made without them stays without them: it is never said again to get them.
    /// </summary>
    public IReadOnlyList<VoiceWord>? FindWords(string key)
    {
        var path = WordsPath(_directory, key);

        if (!File.Exists(path))
            return null;

        try
        {
            var words = JsonSerializer.Deserialize<List<VoiceWord>>(File.ReadAllText(path), WordsFormat);

            Touch(path);

            return words;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Keeps the word timings of a clip beside it.</summary>
    public void AddWords(string key, IReadOnlyList<VoiceWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        Directory.CreateDirectory(_directory);
        Replace(WordsPath(_directory, key), part => File.WriteAllText(part, JsonSerializer.Serialize(words, WordsFormat)));
    }

    /// <summary>Writes a file under a name of its own beside <paramref name="path"/>, then moves it over it.</summary>
    private static void Replace(string path, Action<string> write)
    {
        var part = $"{path}.{Guid.NewGuid():N}.part";

        try
        {
            write(part);
            File.Move(part, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(part))
                File.Delete(part);
        }
    }

    private static readonly JsonSerializerOptions WordsFormat = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private static string WordsPath(string folder, string key) => Path.Combine(folder, $"{key}.words.json");

    private static CachedClip? Read(string folder, string key, string extension)
    {
        var audio = AudioPath(folder, key, extension);
        var length = LengthPath(folder, key);

        if (!File.Exists(audio) || !File.Exists(length))
            return null;

        // A length that will not parse means the pair was written by something else, or half
        // written by a run that died. Treating it as a miss costs one synthesis; trusting it costs
        // a film with the timing wrong and no clue why.
        return int.TryParse(File.ReadAllText(length).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms)
            ? new CachedClip(audio, ms)
            : null;
    }

    /// <summary>
    /// Marks a clip as used now, so pruning counts from its last use and not from when it was made.
    /// A cache somebody shared read-only refuses, and that is fine: it is not pruned by Cueline.
    /// </summary>
    private static void Touch(params string[] files)
    {
        var now = DateTime.UtcNow;

        foreach (var file in files)
        {
            try
            {
                File.SetLastWriteTimeUtc(file, now);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A read-only or shared cache: the clip is still used, only its age is not refreshed.
            }
        }
    }

    private static string AudioPath(string folder, string key, string extension) => Path.Combine(folder, $"{key}.{extension}");

    private static string LengthPath(string folder, string key) => Path.Combine(folder, $"{key}.ms");
}
