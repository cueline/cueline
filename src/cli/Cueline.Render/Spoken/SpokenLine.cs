namespace Cueline.Render.Spoken;

/// <summary>
/// A paragraph made ready for one engine: every piece in a form that engine understands, and what
/// the speech cache keys it by.
/// <para>
/// <b>The key is what is said, not how it travels.</b> <see cref="Canonical"/> is the paragraph's
/// spoken form — the substituted text, with a short description of anything that is not plain text
/// (phonemes, spelling, another language, a pause). A word said through <c>&lt;sub&gt;</c> and the
/// same word substituted into the text are the same clip; a paragraph with nothing of the kind is
/// keyed by its text alone, so a clip made without a lexicon is still found.
/// </para>
/// </summary>
internal sealed record SpokenLine(IReadOnlyList<SpokenNode> Nodes)
{
    /// <summary>What the speech cache keys this paragraph by. See <see cref="SpokenLine"/>.</summary>
    public string Canonical => string.Concat(Nodes.Select(n => n.Canonical));

    /// <summary>The paragraph as plain text, for an engine that reads nothing else.</summary>
    public string PlainText => string.Concat(Nodes.Select(n => n.Plain));

    /// <summary>Whether this is text alone, with nothing an engine has to be told about.</summary>
    public bool IsText => Nodes.All(n => n is WordsNode);

    /// <summary>A paragraph of plain text.</summary>
    public static SpokenLine Text(string text) => new([new WordsNode(text)]);

    /// <summary>
    /// The elements in this paragraph that a voice may refuse although its service has them —
    /// <c>phoneme</c>, <c>lang</c>, <c>emphasis</c> — in the order first met; empty when there are none.
    /// Support for these differs by voice and locale, and the documentation does not list every case.
    /// </summary>
    public IReadOnlyList<string> Risky => [.. Walk(Nodes).Select(Name).OfType<string>().Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// The same paragraph with every <see cref="Risky"/> element said as text: phonemes as the entry's
    /// <c>say</c> (or the written word), another language and stress as the plain words. What a voice
    /// that refused them is asked to say the second time. Its <see cref="Canonical"/> is that of the
    /// text it says, so the clip is keyed by what is in it.
    /// </summary>
    public SpokenLine Downgraded() => new(Merge([.. Nodes.SelectMany(Down)]));

    private static IEnumerable<SpokenNode> Down(SpokenNode node) => node switch
    {
        PhonemeNode phoneme => phoneme.Fallback == phoneme.Written
            ? [new WordsNode(phoneme.Written)]
            : [new AliasNode(phoneme.Written, phoneme.Fallback)],
        LanguageNode language => language.Inner.SelectMany(Down),
        EmphasisNode emphasis => emphasis.Inner.SelectMany(Down),
        _ => [node],
    };

    private static IEnumerable<SpokenNode> Walk(IReadOnlyList<SpokenNode> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;

            var inner = node switch
            {
                LanguageNode language => language.Inner,
                EmphasisNode emphasis => emphasis.Inner,
                _ => [],
            };

            foreach (var found in Walk(inner))
                yield return found;
        }
    }

    private static string? Name(SpokenNode node) => node switch
    {
        PhonemeNode => "phoneme",
        LanguageNode => "lang",
        EmphasisNode => "emphasis",
        _ => null,
    };

    private static List<SpokenNode> Merge(List<SpokenNode> nodes)
    {
        var merged = new List<SpokenNode>(nodes.Count);

        foreach (var node in nodes)
        {
            if (node is WordsNode next && merged.Count > 0 && merged[^1] is WordsNode previous)
                merged[^1] = new WordsNode(previous.Text + next.Text);
            else
                merged.Add(node);
        }

        return merged;
    }
}
