using Cueline.Playwright;
using Cueline.Playwright.NUnit;

using NUnit.Framework;

namespace Cueline.Adapter.NUnit.Tests;

/// <summary>
/// One story, to answer the one question a compiler cannot: does NUnit find and run a test method
/// it inherited from another assembly?
/// <para>
/// <c>[TestFixture]</c> is here because it has to be. NUnit does not pick up a class whose only
/// test is inherited across an assembly boundary, and the way that fails is the bad way: the suite
/// reports success and the story simply never ran. This file is what turns that into a failure.
/// </para>
/// </summary>
[TestFixture]
public sealed class TheStoryRuns : PlaywrightStoryTest
{
    protected override PlaywrightOptions Options => new() { Url = Proof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(Proof.ThePageOpenedAsync(() => Page)),
    ];
}
