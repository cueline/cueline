namespace Cueline.Tests;

/// <summary>A step's still for the guide, taken the same way by every engine.</summary>
public sealed class StepStillsTests : IDisposable
{
    private readonly TempFolder folder = new();

    [Fact]
    public async Task Writes_the_screen_and_the_control_it_could_cut()
    {
        var written = new List<string>();

        var still = await StepStills.TakeAsync(
            folder, "TestOptions", 3, [new Mark(100, 100, 80, 30)], (1920, 1080),
            path => { written.Add(path); return Task.CompletedTask; },
            (path, _) => { written.Add(path); return Task.FromResult(true); });

        Assert.NotNull(still.Control);
        Assert.Equal(2, written.Count);
        Assert.True(Directory.Exists(Path.GetDirectoryName(written[0])));
    }

    [Fact]
    public async Task Keeps_the_screen_alone_when_no_control_can_be_cut()
    {
        var still = await StepStills.TakeAsync(
            folder, "TestOptions", 1, [new Mark(100, 100, 80, 30)], null,
            _ => Task.CompletedTask,
            (_, _) => throw new InvalidOperationException("No crop without a size."));

        Assert.Null(still.Control);
    }

    [Fact]
    public async Task Refuses_a_run_that_takes_no_stills()
    {
        var error = await Assert.ThrowsAsync<CuelineException>(() => StepStills.TakeAsync(
            null, "TestOptions", 1, [], null, _ => Task.CompletedTask, (_, _) => Task.FromResult(true)));

        Assert.Contains("TestOptions", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => folder.Dispose();
}
