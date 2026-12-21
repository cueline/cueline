using Cueline.Playwright;
using Cueline.Playwright.XUnit;

namespace Cueline.Adapter.XUnit.Tests;

/// <summary>
/// One story, to answer the one question a compiler cannot: does xUnit find and run a test method
/// it inherited from another assembly?
/// <para>
/// Nothing is repeated here. xUnit needs no attribute on the class, which is the difference worth
/// having written down next to the two frameworks that do.
/// </para>
/// </summary>
public sealed class TheStoryRuns : PlaywrightStoryTest
{
    protected override PlaywrightOptions Options => new() { Url = Proof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(Proof.ThePageOpenedAsync(() => Page)),
    ];
}
