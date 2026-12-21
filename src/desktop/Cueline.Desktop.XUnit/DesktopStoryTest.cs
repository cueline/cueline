using Xunit;

namespace Cueline.Desktop.XUnit;

/// <summary>
/// A desktop story for xUnit: inherit, describe the steps, and the application is opened, the
/// recording started and stopped, and the test itself inherited. Everything but the attributes is
/// in <see cref="StoryTest{TOptions, TStage}"/>.
/// <para>
/// xUnit has no setup attribute, so the run is opened and closed through <see cref="IAsyncLifetime"/>.
/// Nothing has to be repeated on the story: xUnit finds a test method inherited from another assembly.
/// </para>
/// <para>
/// <b>Desktop stories never run side by side</b>: one screen, one pointer, one keyboard focus. Every
/// desktop story is in one collection (<see cref="Sequence"/>), which xUnit plays one class at a time, and
/// opening the application waits for any other desktop story in the process to close first.
/// </para>
/// </summary>
[Collection(Sequence)]
public abstract partial class DesktopStoryTest : StoryTest<DesktopOptions, IDesktopStage>, IAsyncLifetime
{
    /// <summary>The xUnit collection every desktop story belongs to.</summary>
    public const string Sequence = "Cueline desktop stories";

    /// <summary>Prepares the run; nothing is opened until the fixture is set up.</summary>
    protected DesktopStoryTest()
        : base(story => new DesktopRun(story), StoryTurn.Desktop)
    {
    }
}
