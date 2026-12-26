using System.Globalization;
using System.Text;

namespace Cueline.Analyzers;

/// <summary>
/// Reads JSON the way <c>cueline.json</c> is read — comments and trailing commas allowed, keys without
/// regard to case — into a plain tree: an object is a dictionary, an array a list, a number a
/// <see cref="JsonNumber"/>, and strings, <c>true</c>, <c>false</c> and <c>null</c> are themselves.
/// <para>
/// A parser of its own because an analyzer runs inside whichever compiler loads it, and System.Text.Json
/// is not one of the things every compiler carries.
/// </para>
/// </summary>
internal sealed class LenientJson
{
    private readonly string _text;

    private int _at;

    private LenientJson(string text) => _text = text;

    /// <summary>Parses a whole document.</summary>
    /// <exception cref="FormatException">It is not JSON, with where and why.</exception>
    public static object? Parse(string text)
    {
        var reader = new LenientJson(text);

        reader.Skip();

        var value = reader.Value();

        reader.Skip();

        if (reader._at < text.Length)
            throw reader.Error("more after the end of the value");

        return value;
    }

    /// <summary>Whether <paramref name="text"/> is JSON; <paramref name="why"/> says why not.</summary>
    public static bool TryParse(string text, out object? value, out string why)
    {
        try
        {
            value = Parse(text);
            why = string.Empty;

            return true;
        }
        catch (FormatException ex)
        {
            value = null;
            why = ex.Message;

            return false;
        }
    }

    /// <summary>A property of an object, without regard to case, or <c>null</c> when it has none (or is not an object).</summary>
    public static object? Get(object? node, string name)
        => node is Dictionary<string, object?> map && map.TryGetValue(name, out var value) ? value : null;

    /// <summary>Whether an object has a property, without regard to case, even one that is <c>null</c>.</summary>
    public static bool Has(object? node, string name)
        => node is Dictionary<string, object?> map && map.ContainsKey(name);

    /// <summary>A scalar as <c>[CuelineMeta]</c> would hold it, or <c>null</c> for JSON's null.</summary>
    public static string? Text(object? value) => value switch
    {
        null => null,
        string s => s,
        bool b => b ? "true" : "false",
        JsonNumber n => n.Text,
        _ => string.Empty,
    };

    private object? Value()
    {
        if (_at >= _text.Length)
            throw Error("the text ends where a value was expected");

        switch (_text[_at])
        {
            case '{':
                return Object();
            case '[':
                return Array();
            case '"':
                return String();
            case 't':
                return Word("true", true);
            case 'f':
                return Word("false", false);
            case 'n':
                return Word("null", null);
            default:
                return Number();
        }
    }

    private Dictionary<string, object?> Object()
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        _at++;
        Skip();

        while (Peek() != '}')
        {
            if (Peek() != '"')
                throw Error("a property name in double quotes was expected");

            var name = String();

            Skip();
            Expect(':');
            Skip();
            map[name] = Value();
            Skip();

            if (Peek() == ',')
            {
                _at++;
                Skip();
                continue;
            }

            if (Peek() != '}')
                throw Error("',' or '}' was expected");
        }

        _at++;

        return map;
    }

    private List<object?> Array()
    {
        var list = new List<object?>();

        _at++;
        Skip();

        while (Peek() != ']')
        {
            list.Add(Value());
            Skip();

            if (Peek() == ',')
            {
                _at++;
                Skip();
                continue;
            }

            if (Peek() != ']')
                throw Error("',' or ']' was expected");
        }

        _at++;

        return list;
    }

    private string String()
    {
        var built = new StringBuilder();

        _at++;

        while (true)
        {
            if (_at >= _text.Length)
                throw Error("a string is not closed");

            var c = _text[_at++];

            if (c == '"')
                return built.ToString();

            if (c != '\\')
            {
                built.Append(c);
                continue;
            }

            built.Append(Escaped());
        }
    }

    /// <summary>The character a backslash and what follows it stand for, the reader moved past them.</summary>
    private char Escaped()
    {
        if (_at >= _text.Length)
            throw Error("a string is not closed");

        var escaped = _text[_at++];

        if (escaped == 'u')
            return UnicodeEscape();

        if (Simple(escaped) is { } character)
            return character;

        // Back onto the character that is wrong, so the column points at it and not past it.
        _at--;

        throw Error($"'\\{escaped}' is not an escape");
    }

    /// <summary>The character a one-letter escape stands for, or <c>null</c> when the letter is not one.</summary>
    private static char? Simple(char escaped) => escaped switch
    {
        '"' => '"',
        '\\' => '\\',
        '/' => '/',
        'b' => '\b',
        'f' => '\f',
        'n' => '\n',
        'r' => '\r',
        't' => '\t',
        _ => null,
    };

    /// <summary>The character of the four hexadecimal digits after <c>\u</c>, the reader moved past them.</summary>
    private char UnicodeEscape()
    {
        // AllowHexSpecifier and not HexNumber, which would let spaces stand in for digits.
        if (_at + 4 > _text.Length
            || !int.TryParse(_text.Substring(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
            throw Error("\\u is followed by four hexadecimal digits");

        _at += 4;

        return (char)code;
    }

    private object? Word(string word, object? value)
    {
        if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0)
            throw Error("a value was expected");

        _at += word.Length;

        return value;
    }

    private JsonNumber Number()
    {
        var start = _at;

        while (_at < _text.Length && (char.IsDigit(_text[_at]) || _text[_at] is '-' or '+' or '.' or 'e' or 'E'))
            _at++;

        var written = _text.Substring(start, _at - start);

        if (written.Length == 0
            || !double.TryParse(written, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            throw Error("a value was expected");

        return new JsonNumber(written);
    }

    private void Expect(char c)
    {
        if (Peek() != c)
            throw Error($"'{c}' was expected");

        _at++;
    }

    private char Peek() => _at < _text.Length ? _text[_at] : '\0';

    /// <summary>Whitespace, <c>// comments</c> and <c>/* comments */</c>.</summary>
    private void Skip()
    {
        while (_at < _text.Length)
        {
            if (char.IsWhiteSpace(_text[_at]))
            {
                _at++;
            }
            else if (_text[_at] == '/' && _at + 1 < _text.Length && _text[_at + 1] == '/')
            {
                while (_at < _text.Length && _text[_at] != '\n')
                    _at++;
            }
            else if (_text[_at] == '/' && _at + 1 < _text.Length && _text[_at + 1] == '*')
            {
                var end = _text.IndexOf("*/", _at + 2, StringComparison.Ordinal);

                if (end < 0)
                    throw Error("a comment is not closed");

                _at = end + 2;
            }
            else
            {
                return;
            }
        }
    }

    private FormatException Error(string why)
    {
        var line = 1;
        var column = 1;

        for (var i = 0; i < _at && i < _text.Length; i++)
        {
            if (_text[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return new FormatException($"{why} (line {line}, column {column}).");
    }
}
