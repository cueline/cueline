namespace Cueline.Tests;

/// <summary>Typing one character at a time, as the reader sees a character.</summary>
public sealed class TypingTests
{
    [Fact]
    public async Task Types_a_letter_with_its_accent_and_an_emoji_as_one_character_each()
    {
        var typed = new List<string>();

        await Typing.EachAsync("e\u0301a😀", Tempo.Fast with { TypingDelay = TimeSpan.Zero }, typed.Add);

        Assert.Equal(["e\u0301", "a", "😀"], typed);
    }

    [Fact]
    public async Task Stops_between_characters_when_cancelled()
    {
        var typed = new List<string>();
        using var cancel = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Typing.EachAsync(
            "abc",
            Tempo.Human with { TypingDelay = TimeSpan.FromSeconds(30) },
            character => { typed.Add(character); cancel.Cancel(); },
            cancel.Token));

        Assert.Equal(["a"], typed);
    }
}
