using Cueline.Artifacts;

using Xunit;

namespace Cueline.Conformance;

/// <summary>
/// The Selenium example held to the same cases as the Playwright one.
/// <para>
/// Its story is the Playwright example's <c>ReadingAnEntry</c>, written on Selenium WebDriver.
/// What a story reads into does not depend on what plays it, so it has to read into the case's
/// <c>steps.json</c> byte for byte — and from there everything the renderer makes of a run is the same
/// code (<see cref="LanguageNeutral"/>, <see cref="Conformance"/>). Its timeline cannot be compared:
/// it is measured in a real browser, like every timeline here.
/// </para>
/// </summary>
[Trait("Category", "Conformance")]
public sealed class Selenium
{
    /// <summary>
    /// Why: a story written on Selenium is promised the same film as the same story on Playwright, and
    /// the film starts from what the story reads into. Every Selenium story in the example has a frozen
    /// case of the same slug, and reads into its steps.json without a byte of difference.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_selenium_story_reads_into_the_steps_of_its_playwright_twin()
    {
        var stories = typeof(Atlas.Selenium.Example.Stories.ReadingAnEntry).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && StoryReader.Describes(type))
            .Select(StoryReader.Read)
            .ToList();

        Assert.NotEmpty(stories);

        foreach (var story in stories)
        {
            var frozen = Path.Combine(Sandbox.Cases, Case.FolderFor(story), StepsFile.FileName);

            Assert.True(File.Exists(frozen), $"The Selenium story '{story.Slug}' has no Playwright case to be held to.");
            Assert.Equal(File.ReadAllText(frozen), StepsFile.ToJson(story));
        }
    }
}
