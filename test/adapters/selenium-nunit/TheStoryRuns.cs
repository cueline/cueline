using Cueline.Selenium;
using Cueline.Selenium.NUnit;

using NUnit.Framework;

namespace Cueline.Adapter.Selenium.NUnit.Tests;

/// <summary>
/// One Selenium story, to answer the one question a compiler cannot: does NUnit find and run a test
/// method it inherited from another assembly?
/// <para>
/// <c>[TestFixture]</c> is here because it has to be: NUnit does not pick up a class whose only test
/// is inherited across an assembly boundary.
/// </para>
/// </summary>
[TestFixture]
public sealed class TheStoryRuns : SeleniumStoryTest
{
    protected override SeleniumOptions Options => new() { Url = SeleniumProof.Page };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still().Cue("en", "A page."),
        Step.Do(SeleniumProof.ThePageOpenedAsync(() => Driver)),
    ];
}
