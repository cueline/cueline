using System.Net;

using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>The list of Piper voices, read from Piper's own index at one fixed revision; every answer here is a fake.</summary>
public sealed class PiperVoicesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string IndexJson = """
        {
          "pl_PL-gosia-medium": { "quality": "medium", "language": { "code": "pl_PL", "name_english": "Polish", "country_english": "Poland" } },
          "en_US-ljspeech-high": { "quality": "high", "language": { "code": "en_US", "name_english": "English", "country_english": "United States" } },
          "pl_PL-darkman-medium": { "quality": "medium", "language": { "code": "pl_PL", "name_english": "Polish", "country_english": "Poland" } }
        }
        """;

    /// <summary>
    /// Why: the list and the install read the voice repository from one place at one revision; a list
    /// read from a moving branch named voices the pinned revision did not have.
    /// </summary>
    [Fact]
    public void The_list_is_read_at_the_pinned_revision_of_the_one_repository()
    {
        Assert.Equal($"{PiperVoices.Repository}/resolve/{PiperVoices.Revision}/voices.json", PiperVoices.Index);
        Assert.DoesNotContain("/resolve/main/", PiperVoices.Index, StringComparison.Ordinal);
        Assert.Equal(PiperVoices.Repository, Piper.VoicesRepository);
        Assert.Equal(PiperVoices.Revision, Piper.PinnedRevision);
    }

    /// <summary>Why: <c>cueline voices piper pl</c> shows that language's voices only, in a stable order, with what they are.</summary>
    [Fact]
    public async Task Lists_one_language_sorted_and_described()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.OK, IndexJson);

        var voices = await new PiperVoices(http.Client).ListVoicesAsync("pl", Ct);

        Assert.Equal(["pl_PL-darkman-medium", "pl_PL-gosia-medium"], voices.Select(v => v.Id));
        Assert.All(voices, v => Assert.Equal("pl_PL", v.Language));
        Assert.Equal("Polish (Poland) · medium", voices[0].Description);
        Assert.Equal(PiperVoices.Index, Assert.Single(http.Requests).Uri.ToString());
    }

    /// <summary>Why: with no language asked, every voice of the index is listed.</summary>
    [Fact]
    public async Task Lists_every_voice_when_no_language_is_asked()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.OK, IndexJson);

        var voices = await new PiperVoices(http.Client).ListVoicesAsync(null, Ct);

        Assert.Equal(3, voices.Count);
    }

    /// <summary>Why: an index that cannot be read is said with its address and status, not as an empty list.</summary>
    [Fact]
    public async Task An_unreadable_index_is_said_with_its_address()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.NotFound, "{}");

        var error = await Assert.ThrowsAsync<RenderException>(() => new PiperVoices(http.Client).ListVoicesAsync("pl", Ct));

        Assert.Contains(PiperVoices.Index, error.Message, StringComparison.Ordinal);
        Assert.Contains("404", error.Message, StringComparison.Ordinal);
    }
}
