using System.Text.Json;

using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>A list of names in <c>cueline.json</c>, written as one string or as a list of them: <c>"index.extra[].files"</c>.</summary>
public sealed class OneOrManyConverterTests
{
    [Theory]
    [InlineData("""{ "files": "*.pdf" }""", new[] { "*.pdf" })]
    [InlineData("""{ "files": ["*.pdf", "*.docx"] }""", new[] { "*.pdf", "*.docx" })]
    [InlineData("""{ "files": [] }""", new string[0])]
    [InlineData("""{ }""", new string[0])]
    public void Files_are_one_name_or_a_list_of_them(string json, string[] expected)
        => Assert.Equal(expected, Read(json).Files);

    /// <summary>
    /// Why: anything else is refused with what the key takes, so the person who wrote it knows how to
    /// write it, rather than the section quietly listing every file.
    /// </summary>
    [Theory]
    [InlineData("""{ "files": 3 }""", "a name, or a list of names")]
    [InlineData("""{ "files": { "name": "*.pdf" } }""", "a name, or a list of names")]
    [InlineData("""{ "files": ["*.pdf", 3] }""", "holds strings only")]
    [InlineData("""{ "files": [["*.pdf"]] }""", "holds strings only")]
    public void Anything_but_names_is_refused_with_what_the_key_takes(string json, string said)
    {
        var error = Assert.Throws<JsonException>(() => Read(json));

        Assert.Contains(said, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Files_are_written_back_as_a_list_even_when_there_is_one()
    {
        var json = JsonSerializer.Serialize(new IndexExtraEntry { Folder = "docs", Files = ["*.pdf"] }, ProjectConfig.Reading);

        Assert.Contains("\"Files\":[\"*.pdf\"]", json, StringComparison.Ordinal);
        Assert.Equal(["*.pdf"], Read(json).Files);
    }

    private static IndexExtraEntry Read(string json) => JsonSerializer.Deserialize<IndexExtraEntry>(json, ProjectConfig.Reading)!;
}
