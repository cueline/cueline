using Cueline.Playwright;
using Cueline.Playwright.MSTest;

namespace Cueline.Adapter.MSTest.Tests;

/// <summary>
/// One story, to answer the one question a compiler cannot: does MSTest find and run a test method
/// it inherited from another assembly?
/// <para>
/// <c>[TestClass]</c> is here because it has to be, the same way NUnit needs <c>[TestFixture]</c>.
/// </para>
/// </summary>
[TestClass]
public sealed class TheStoryRuns : PlaywrightStoryTest
{
    protected override PlaywrightOptions Options => new() { Url = Proof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(Proof.ThePageOpenedAsync(() => Page)),
    ];
}
