using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>A story's slug checked once against the rule its films need, and a string again where it leaves.</summary>
public sealed class StorySlugTests
{
    /// <summary>
    /// Why: whatever a story may publish as is taken as it is written — the rule is only what its films
    /// need, so a slug from [CuelineStory(Slug = ...)] is never refused for its shape.
    /// </summary>
    [Theory]
    [InlineData("how-to-add-a-customer")]
    [InlineData("intro-2")]
    [InlineData("A-Story")]
    [InlineData("x")]
    public void Takes_a_slug_as_it_is_written(string written)
    {
        Assert.True(StorySlug.TryParse(written, out var slug));
        Assert.Equal(written, slug.Value);
        Assert.Equal(written, slug.ToString());
        Assert.Equal(StorySlug.Parse(written), slug);
        Assert.Null(StorySlug.Problem(written));
    }

    /// <summary>
    /// Why: a film's files are told apart by what follows the first '.', so a slug with one is refused as
    /// films have always refused it — the same exception and the same advice.
    /// </summary>
    [Fact]
    public void Refuses_a_slug_with_a_dot_as_films_do()
    {
        Assert.False(StorySlug.TryParse("intro.v2", out var slug));
        Assert.Equal(default, slug);

        var thrown = Assert.Throws<ProjectConfigException>(() => StorySlug.Parse("intro.v2"));

        Assert.Equal(StorySlug.Problem("intro.v2"), thrown.Message);
        Assert.Contains("\"intro-v2\"", thrown.Message, StringComparison.Ordinal);
        Assert.Throws<ProjectConfigException>(() => (StorySlug)"intro.v2");
    }

    /// <summary>Why: an empty slug names no film; it is refused as an argument, and TryParse says no.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Refuses_an_empty_slug(string written)
    {
        Assert.False(StorySlug.TryParse(written, out _));
        Assert.Throws<ArgumentException>(() => StorySlug.Parse(written));
    }

    /// <summary>Why: a null is no slug either, and TryParse says so instead of throwing.</summary>
    [Fact]
    public void Takes_null_as_no_slug()
        => Assert.False(StorySlug.TryParse(null, out _));

    /// <summary>Why: the slug turns back into the string paths and contract files are made of, by itself.</summary>
    [Fact]
    public void Converts_back_to_its_string()
    {
        string written = StorySlug.Parse("adding-a-pet");

        Assert.Equal("adding-a-pet", written);
    }

    /// <summary>
    /// Why: a slug never set must not name the films folder itself as a film's; its value throws, while
    /// ToString stays safe for messages and the debugger.
    /// </summary>
    [Fact]
    public void A_default_slug_has_no_value()
    {
        var unset = default(StorySlug);

        Assert.Throws<InvalidOperationException>(() => unset.Value);
        Assert.Throws<InvalidOperationException>(() => (string)unset);
        Assert.Equal(string.Empty, unset.ToString());
    }
}
