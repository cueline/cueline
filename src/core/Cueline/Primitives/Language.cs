using System.Diagnostics.CodeAnalysis;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// A language Cueline ships a film in, already in its canonical BCP 47 form (<see cref="LanguageCode"/>):
/// <c>en</c>, <c>pt-BR</c>, <c>zh-Hant-TW</c>. Two spellings of one language are one value, so it can
/// key a dictionary and name a folder without anyone normalising it again.
/// <para>
/// A story keeps writing languages as strings (<c>Step.Cue("pl", ...)</c>) and so do the contract files;
/// a string becomes a <see cref="Language"/> once, where it is read, and turns back into one by itself.
/// </para>
/// </summary>
internal readonly record struct Language
{
    private readonly string? _value;

    private Language(string canonical) => _value = canonical;

    /// <summary>English, what a project that names no language of its own is made in.</summary>
    public static Language English { get; } = new("en");

    /// <summary>
    /// The canonical code.
    /// <para>
    /// <c>default(Language)</c> holds no language and throws here rather than giving an empty string:
    /// an empty language would quietly become a speech-cache key or a film folder named after nothing.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">This is <c>default(Language)</c>.</exception>
    public string Value => _value ?? throw new InvalidOperationException("A language was used before it was set.");

    /// <summary>
    /// The primary subtag alone, in lower case: <c>pt</c> for <c>pt-BR</c>. What a voice list, a
    /// template or a service that knows no regions is asked for.
    /// </summary>
    public string Primary => Value.Split('-')[0];

    /// <summary>The language <paramref name="code"/> names, in any spelling: <c>en</c>, <c>PT_br</c>, <c>sr-latn-rs</c>.</summary>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not a language code.</exception>
    public static Language Parse(string code)
        => TryParse(code, out var language)
            ? language
            : throw new ArgumentException($"'{code}' is not a language code.", nameof(code));

    /// <summary>The language <paramref name="code"/> names; <c>false</c> when it is not a language code.</summary>
    public static bool TryParse([NotNullWhen(true)] string? code, out Language language)
    {
        language = LanguageCode.TryNormalize(code, out var canonical) ? new Language(canonical) : default;

        return language._value is not null;
    }

    /// <summary>Checks <paramref name="code"/>, as <see cref="Parse"/> does.</summary>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not a language code.</exception>
    public static explicit operator Language(string code) => Parse(code);

    /// <summary>The canonical code, for the strings the contract files, paths and messages are made of.</summary>
    public static implicit operator string(Language language) => language.Value;

    /// <summary>
    /// The canonical code; empty for <c>default(Language)</c>, so a message or the debugger showing one
    /// does not throw while it is reporting something else.
    /// </summary>
    public override string ToString() => _value ?? string.Empty;
}
