using System.Text;
using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

internal sealed partial class ElevenLabsEngine
{
    /// <summary>
    /// The audio and the words of an answer from <c>/with-timestamps</c>: the audio in base64, and
    /// when each character of the text sent starts and ends. Characters are joined into words at
    /// spaces; a tag sent inside the text (a break, a phoneme) is not a word.
    /// </summary>
    internal static (byte[] Audio, IReadOnlyList<VoiceWord> Words) Timed(string json, string voice)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var audio = Convert.FromBase64String(JsonFields.Text(root, "audio_base64"));
            var words = new List<VoiceWord>();

            if (root.TryGetProperty("alignment", out var alignment) && alignment.ValueKind == JsonValueKind.Object)
            {
                var characters = Strings(alignment, "characters");
                var starts = Numbers(alignment, "character_start_times_seconds");
                var ends = Numbers(alignment, "character_end_times_seconds");
                var count = Math.Min(characters.Count, Math.Min(starts.Count, ends.Count));
                var word = new StringBuilder();
                var start = 0.0;
                var end = 0.0;
                var inTag = false;

                for (var i = 0; i <= count; i++)
                {
                    var c = i < count ? characters[i] : " ";

                    // A tag Cueline sent (a break, a phoneme) — not a "<" that is simply part of the text,
                    // such as "a < b", even when a ">" comes later in the paragraph.
                    if (c == "<" && StartsTag(characters, i, count))
                        inTag = true;

                    if (inTag)
                    {
                        if (c == ">")
                            inTag = false;

                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(c))
                    {
                        if (word.Length > 0)
                            words.Add(new VoiceWord(word.ToString(), FfmpegValues.Ms(start), FfmpegValues.Ms(end)));

                        word.Clear();
                        continue;
                    }

                    if (word.Length == 0)
                        start = starts[i];

                    word.Append(c);
                    end = ends[i];
                }
            }

            return (audio, words);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            throw new RenderException($"{Service} answered for voice '{voice}' with something that is not audio and timings.", ex);
        }
    }

    private static List<string> Strings(JsonElement element, string name)
        => element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(e => e.GetString() ?? string.Empty)]
            : [];

    private static List<double> Numbers(JsonElement element, string name)
        => element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(e => e.GetDouble())]
            : [];

    /// <summary>The tags <see cref="Text(SpokenLine)"/> puts into a paragraph, as they begin.</summary>
    private static readonly string[] SentTags = ["<break ", "<phoneme ", "</phoneme>"];

    /// <summary>Whether the alignment's characters from <paramref name="at"/> spell the start of a tag Cueline sent.</summary>
    private static bool StartsTag(List<string> characters, int at, int count)
    {
        var ahead = new StringBuilder();

        for (var i = at; i < count && ahead.Length < 10; i++)
            ahead.Append(characters[i]);

        var text = ahead.ToString();

        return SentTags.Any(tag => text.StartsWith(tag, StringComparison.Ordinal));
    }
}
