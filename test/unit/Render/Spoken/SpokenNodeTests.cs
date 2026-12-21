using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The marked-up parts of a spoken sentence — emphasis, another language, a pause — written back as
/// the markup they were read from, and as the plain words a subtitle shows.
/// </summary>
public sealed class SpokenNodeTests
{
    private static readonly SpokenNode[] Word = [new WordsNode("Lumenport")];

    /// <summary>
    /// Why: the canonical form is part of a clip's cache key; written back differently from the markup
    /// it came from, the same sentence would be said, and paid for, again.
    /// </summary>
    [Fact]
    public void Each_part_writes_back_the_markup_it_was_read_from()
    {
        Assert.Equal("[[em:Lumenport]]", new EmphasisNode(Word).Canonical);
        Assert.Equal("[[lang:pl|Lumenport]]", new LanguageNode(Language.Parse("pl"), Word).Canonical);
        Assert.Equal("[[pause:400]]", new PauseNode(400).Canonical);
    }

    /// <summary>Why: subtitles show what is said, never the markup and never a pause.</summary>
    [Fact]
    public void A_subtitle_shows_the_words_alone()
    {
        Assert.Equal("Lumenport", new EmphasisNode(Word).Plain);
        Assert.Equal("Lumenport", new LanguageNode(Language.Parse("pl"), Word).Plain);
        Assert.Equal(string.Empty, new PauseNode(400).Plain);
    }
}
