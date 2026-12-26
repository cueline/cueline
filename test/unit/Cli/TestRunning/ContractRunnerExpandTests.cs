using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>What may be pasted into the line a shell runs.</summary>
public sealed class ContractRunnerExpandTests
{
    /// <summary>
    /// Why: a slug or a language goes into a shell's line, where it could run a command of its own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("a-story & calc", "pl")]
    [InlineData("a-story;ls", null)]
    [InlineData("$(ls)", null)]
    [InlineData("a-story", "pl|more")]
    [InlineData("a-story", "%PATH%")]
    public void Refuses_a_slug_or_language_a_shell_could_run(string slug, string? language)
        => Assert.Throws<RenderException>(() => ContractRunner.Expand("run {story} {lang}", slug, language));

    /// <summary>
    /// Why: a value starting with '-' would be read by the test command as an option.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("--settings", null)]
    [InlineData("a-story", "-v")]
    public void Refuses_a_slug_or_language_that_reads_as_an_option(string slug, string? language)
        => Assert.Throws<RenderException>(() => ContractRunner.Expand("run {story} {lang}", slug, language));

    /// <summary>
    /// Why: a check that refuses ordinary names would be taken out altogether, and the shell would get anything.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Takes_letters_digits_dashes_and_underscores()
        => Assert.Equal("run A_story-2 pt-BR", ContractRunner.Expand("run {story} {lang}", "A_story-2", "pt-BR"));
}
