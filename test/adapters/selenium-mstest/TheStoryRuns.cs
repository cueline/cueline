using Cueline.Selenium;
using Cueline.Selenium.MSTest;

namespace Cueline.Adapter.Selenium.MSTest.Tests;

/// <summary>
/// One Selenium story, to answer the one question a compiler cannot: does MSTest find and run a test
/// method it inherited from another assembly?
/// <para>
/// <c>[TestClass]</c> is here because it has to be, the same way NUnit needs <c>[TestFixture]</c>.
/// </para>
/// </summary>
[TestClass]
public sealed class TheStoryRuns : SeleniumStoryTest
{
    protected override SeleniumOptions Options => new() { Url = SeleniumProof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(SeleniumProof.ThePageOpenedAsync(() => Driver)),
    ];
}
