using System.ComponentModel;

using NUnit.Framework;

using OpenQA.Selenium;

namespace Cueline.Selenium.NUnit;

/// <summary>
/// A Selenium story for NUnit: inherit, describe the steps, and the browser is opened, the
/// recording started and stopped, and the test itself inherited. Everything but the attributes is
/// in <see cref="StoryTest{TOptions, TStage}"/>.
/// <para>
/// <c>[TestFixture]</c> has to be repeated on each story: NUnit will not pick up a class whose only test
/// method is inherited from another assembly.
/// </para>
/// </summary>
[TestFixture]
public abstract class SeleniumStoryTest : StoryTest<SeleniumOptions, ISeleniumStage>
{
    /// <summary>Prepares the run; nothing is opened until the fixture is set up.</summary>
    protected SeleniumStoryTest()
        : base(story => new SeleniumRun(story))
    {
    }

    /// <summary>The driver, for the rare thing no page object covers.</summary>
    protected IWebDriver Driver => ((SeleniumRun)Run).Driver;

    /// <summary>Plays the story. Inherited, so a story declares no test of its own.</summary>
    [Test]
    public Task Plays() => PlayStoryAsync(TestContext.CurrentContext.CancellationToken);

    /// <summary>Opens the browser. NUnit calls this before each story; nothing else should.</summary>
    [SetUp]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task SetUpStoryAsync() => SetUpStoryCoreAsync(TestContext.CurrentContext.CancellationToken);

    /// <summary>Closes the browser, which finishes the video. NUnit calls this after each story; nothing else should.</summary>
    [TearDown]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Task TearDownStoryAsync() => TearDownStoryCoreAsync();
}
