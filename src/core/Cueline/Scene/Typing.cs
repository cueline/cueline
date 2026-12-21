using System.Globalization;

namespace Cueline;

/// <summary>Typing as a viewer sees it: one character at a time, at the tempo's pace.</summary>
internal static class Typing
{
    /// <summary>
    /// Hands <paramref name="type"/> each character of <paramref name="text"/> as the reader sees one — a
    /// letter with its accents, an emoji made of two UTF-16 halves — with the tempo's gap after each.
    /// </summary>
    /// <param name="text">What to type.</param>
    /// <param name="tempo">The pace: <see cref="Tempo.TypingDelay"/> between characters.</param>
    /// <param name="type">Types one character.</param>
    /// <param name="cancellationToken">Cancels the waits.</param>
    public static async Task EachAsync(string text, Tempo tempo, Action<string> type, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(tempo);
        ArgumentNullException.ThrowIfNull(type);

        var characters = StringInfo.GetTextElementEnumerator(text);

        while (characters.MoveNext())
        {
            type(characters.GetTextElement());

            if (tempo.TypingDelay > TimeSpan.Zero)
                await Task.Delay(tempo.TypingDelay, cancellationToken);
        }
    }
}
