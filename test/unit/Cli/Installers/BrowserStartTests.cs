using Cueline.Cli.Installers;

namespace Cueline.Tests;

/// <summary><see cref="BrowserStart.TryAsync"/> against a made-up playwright-core; no browser is started.</summary>
public sealed class BrowserStartTests : IDisposable
{
    private readonly TempFolder root = new TempFolder().Created();

    public void Dispose() => root.Dispose();

    /// <summary>
    /// Why: a check that ended while something it started still holds its error stream is not a browser
    /// that ran out of time to start.
    /// </summary>
    [Fact]
    [Trait("Category", "LocalOnly")]
    public async Task An_error_that_cannot_be_read_in_time_is_not_reported_as_a_start_that_timed_out()
    {
        // The process left behind holds the error stream longer than the check waits for it, then ends.
        File.WriteAllText(Path.Combine(root, "index.js"), """
            exports.chromium = { launch() {
                require('child_process')
                    .spawn(process.execPath, ['-e', 'setTimeout(() => {}, 9000)'], { detached: true, stdio: ['ignore', 'ignore', 2] })
                    .unref();
                process.exit(1);
            } };
            """);

        var said = await BrowserStart.TryAsync(BrowserEngine.Node, root.Path);

        Assert.Equal(BrowserStart.Unread(BrowserEngine.Node), said);
    }
}
