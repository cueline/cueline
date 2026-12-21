using Cueline.Selenium;
using Cueline.Selenium.XUnit;

namespace Cueline.Adapter.Selenium.XUnit.Tests;

/// <summary>
/// One Selenium story, to answer the one question a compiler cannot: does xUnit find and run a test
/// method it inherited from another assembly?
/// <para>
/// Nothing is repeated on the class — xUnit needs no attribute there.
/// </para>
/// </summary>
public sealed class TheStoryRuns : SeleniumStoryTest
{
    protected override SeleniumOptions Options => new() { Url = SeleniumProof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(SeleniumProof.ThePageOpenedAsync(() => Driver)),
    ];
}
