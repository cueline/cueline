using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class SpeechKeyTests
{
    private const string Sentence = "Open the customer list.";

    [Fact]
    public void Gives_the_same_sentence_the_same_key()
        => Assert.Equal(Key(Sentence), Key(Sentence));

    [Fact]
    public void Gives_a_different_sentence_a_different_key()
        => Assert.NotEqual(Key(Sentence), Key("Open the supplier list."));

    /// <summary>
    /// Rewrapping a long sentence in the editor does not change what anyone hears, so it must not
    /// throw away a clip that has already been paid for.
    /// </summary>
    [Fact]
    public void Ignores_how_the_text_happens_to_be_wrapped()
        => Assert.Equal(Key(Sentence), Key("Open  the\n customer\tlist."));

    [Fact]
    public void Changes_with_the_voice()
        => Assert.NotEqual(Key(Sentence), Key(Sentence, voice: "someone-else"));

    [Fact]
    public void Changes_with_the_language()
        => Assert.NotEqual(Key(Sentence), Key(Sentence, language: "pl"));

    [Fact]
    public void Changes_with_the_engine()
        => Assert.NotEqual(Key(Sentence), Key(Sentence, engine: "azure"));

    /// <summary>Keys become file names, and voice identifiers are whatever a provider felt like.</summary>
    [Fact]
    public void Stays_usable_as_a_file_name()
    {
        var key = Key(Sentence, voice: "pl-PL/Agnieszka:Neural v2");

        Assert.DoesNotContain(Path.GetInvalidFileNameChars(), key.Contains);
        Assert.DoesNotContain(' ', key);
    }

    /// <summary>
    /// Why: clips already paid for are found by their key. Shortening long voice descriptions must not
    /// move a single existing clip, so a key of ordinary parts stays byte for byte what it was.
    /// </summary>
    [Fact]
    public void Keeps_the_key_of_short_parts_byte_for_byte()
    {
        Assert.Equal(
            "cc5f270d1755c8a9b8d198fab0d81d6684c87f9929136698405ae387012ecaff-piper-en_us-amy-medium-en",
            Key(Sentence));

        var longest = new string('v', SpeechKey.LongestPart);

        Assert.EndsWith($"-piper-{longest}-en", Key(Sentence, voice: longest), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an OpenAI or Azure voice can carry a whole style description, and a file name made of it
    /// passes the path limit. A long part is shortened to a stable hash that still tells styles apart.
    /// </summary>
    [Fact]
    public void Shortens_a_long_voice_description_to_a_stable_hash()
    {
        var style = "alloy|Speak warmly and calmly, like a patient teacher; " + new string('x', 400);

        var key = Key(Sentence, engine: "openai", voice: style);
        var voicePart = key["cc5f270d1755c8a9b8d198fab0d81d6684c87f9929136698405ae387012ecaff-openai-".Length..^"-en".Length];

        Assert.Equal(SpeechKey.LongestPart, voicePart.Length);
        Assert.StartsWith("alloy_speak_warmly", voicePart, StringComparison.Ordinal);
        Assert.Equal(key, Key(Sentence, engine: "openai", voice: style));
        Assert.NotEqual(key, Key(Sentence, engine: "openai", voice: style + "y"));
        Assert.DoesNotContain(Path.GetInvalidFileNameChars(), key.Contains);
    }

    private static string Key(
        string text,
        string engine = "piper",
        string voice = "en_US-amy-medium",
        string language = "en")
        => SpeechKey.For(text, engine, voice, language);
}
