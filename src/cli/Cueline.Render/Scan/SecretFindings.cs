using System.Text.RegularExpressions;

namespace Cueline.Render.Scan;

/// <summary>
/// What <see cref="SecretDetectors"/> found in one line, in the order found. One stretch of text is one
/// finding: a JWT is not also a random-looking string, so a later match that overlaps an earlier one is
/// dropped.
/// </summary>
internal sealed class SecretFindings
{
    private readonly List<(int Start, int End)> _taken = [];

    /// <summary>The findings so far.</summary>
    public List<SecretMatch> All { get; } = [];

    /// <summary>Adds the text of <paramref name="part"/>, a whole match or one of its groups.</summary>
    public void Add(string kind, Group part) => AddAt(kind, part.Index, part.Value);

    /// <summary>Adds <paramref name="value"/> found at <paramref name="index"/>, unless it overlaps a finding.</summary>
    public void AddAt(string kind, int index, string value)
    {
        if (_taken.Exists(t => index < t.End && t.Start < index + value.Length))
            return;

        _taken.Add((index, index + value.Length));
        All.Add(new SecretMatch(kind, value));
    }
}
