// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.
namespace Cueline.Artifacts;

/// <summary>
/// Dotted paths of <c>cueline.json</c>: which key a path written in a file or an attribute names, and
/// which one a misspelt path most likely meant.
/// </summary>
internal static class SettingPaths
{
    /// <summary>
    /// How well <paramref name="dotted"/> matches a key's <paramref name="pattern"/> — the number of
    /// parts matched literally, without regard to case, with <c>*</c> taking any non-empty part — or
    /// -1 when it does not match at all.
    /// </summary>
    public static int Match(string pattern, string dotted)
    {
        var expected = pattern.Split('.');
        var parts = dotted.Split('.');

        if (expected.Length != parts.Length)
            return -1;

        var literal = 0;

        for (var i = 0; i < parts.Length; i++)
        {
            if (expected[i] == "*")
            {
                if (parts[i].Length == 0)
                    return -1;
            }
            else if (string.Equals(expected[i], parts[i], StringComparison.OrdinalIgnoreCase))
            {
                literal++;
            }
            else
            {
                return -1;
            }
        }

        return literal;
    }

    /// <summary>The pattern a dotted path names — the one that matches most parts literally — or <c>null</c>.</summary>
    public static string? Find(IEnumerable<string> patterns, string dotted)
    {
        string? best = null;
        var bestLiteral = -1;

        foreach (var pattern in patterns)
        {
            var literal = Match(pattern, dotted);

            if (literal > bestLiteral)
            {
                best = pattern;
                bestLiteral = literal;
            }
        }

        return best;
    }

    /// <summary>
    /// The key a misspelt path most likely meant — <c>look.higlight</c> is <c>look.highlight</c> — with
    /// a map's <c>*</c> filled in from the path, or <c>null</c> when none is close.
    /// </summary>
    public static string? Suggest(IEnumerable<string> patterns, string dotted)
    {
        var parts = dotted.Split('.');
        var candidates = patterns.Select(p =>
        {
            var pattern = p.Split('.');

            for (var i = 0; i < pattern.Length && i < parts.Length; i++)
            {
                if (pattern[i] == "*")
                    pattern[i] = parts[i];
            }

            return string.Join(".", pattern);
        });

        return Closest(dotted, candidates);
    }

    /// <summary>
    /// The candidate a misspelt name most likely meant, by edit distance without regard to case, or
    /// <c>null</c> when none is within a few letters of it.
    /// </summary>
    public static string? Closest(string name, IEnumerable<string> candidates)
    {
        var limit = Math.Max(1, Math.Min(3, name.Length / 3));
        string? best = null;
        var bestDistance = int.MaxValue;

        foreach (var candidate in candidates.Distinct(StringComparer.Ordinal))
        {
            var distance = Distance(name.ToLowerInvariant(), candidate.ToLowerInvariant());

            if (distance <= limit && distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>" Did you mean "x"?" for a close candidate, and nothing otherwise — the tail of an error message.</summary>
    public static string DidYouMean(string? suggestion)
        => suggestion is null ? string.Empty : $" Did you mean \"{suggestion}\"?";

    private static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;

                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
