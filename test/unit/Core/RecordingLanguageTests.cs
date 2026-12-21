namespace Cueline.Tests;

/// <summary>
/// The language the command line says is being filmed becomes a folder under the story's own; only a
/// language code may.
/// </summary>
[Collection(RunVariablesCollection.Name)]
public sealed class RecordingLanguageTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void No_language_is_one_recording_for_all_of_them(string? value)
        => Assert.Null(Recording.LanguageFrom(value));

    [Theory]
    [InlineData("pl")]
    [InlineData("pt-BR")]
    [InlineData("zh-Hant-TW")]
    public void A_language_code_is_taken_as_it_is(string value)
        => Assert.Equal(value, Recording.LanguageFrom(value));

    /// <summary>
    /// Why: the value is joined to the story's folder, which is written and cleared. A path or
    /// <c>..</c> would lead the run out of it.
    /// </summary>
    [Theory]
    [InlineData("..")]
    [InlineData("../../elsewhere")]
    [InlineData("pl/..")]
    [InlineData("C:\\Windows")]
    [InlineData("polish")]
    public void Anything_but_a_language_code_is_refused(string value)
    {
        var thrown = Assert.Throws<CuelineException>(() => Recording.LanguageFrom(value));

        Assert.Contains(Recording.LanguageVariableName, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Is_read_from_the_variable_the_command_line_sets()
    {
        using (RunVariables.Language("de"))
            Assert.Equal("de", Recording.Language);

        using (RunVariables.Language(".."))
            Assert.Throws<CuelineException>(() => Recording.Language);
    }
}
