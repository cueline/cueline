using System.Reflection;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>
/// The scan as it is when a project says nothing: a warning, over the film and what is published beside
/// it. Every value here is made up.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class SecretScanDefaultTests : IDisposable
{
    private const string Hex = "9e107d9d372bb6826bd81d3542a419d6";
    private const string Address = "jane.doe@contoso-demo.net";

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public SecretScanDefaultTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    /// <summary>Why: the usual shapes of a key on screen that have no prefix of a known service.</summary>
    [Theory]
    [InlineData("API key: " + Hex)]
    [InlineData("Ocp-Apim-Subscription-Key: " + Hex)]
    [InlineData("sk_0123456789abcdef0123456789abcdef")]
    [InlineData("MYSHOP_API_KEY=abc123def456")]
    [InlineData("MYSHOP_TOKEN=\"abc123def456\"")]
    [InlineData("MYSHOP_SECRET = abc123def456")]
    public void Finds_keys_by_their_label_or_prefix(string line)
        => Assert.Contains(SecretDetectors.Find(line), m => m.Kind == SecretDetectors.ApiKey);

    /// <summary>Why: films of a developer's tools are full of hashes and identifiers that are nobody's secret.</summary>
    [Theory]
    [InlineData("commit 3f786850e387550fdab836ed7e6dc881de23001b")]
    [InlineData("token 3f786850e387550fdab836ed7e6dc881de23001b")]
    [InlineData("https://shop.test/api/key/9e107d9d-372b-b682-6bd8-1d3542a419d6")]
    [InlineData("secret " + Hex + ".png")]
    [InlineData("assets/app." + Hex + ".js")]
    [InlineData("MYSHOP_API_KEY=$MYSHOP_KEY")]
    public void Leaves_hashes_and_identifiers_alone(string line)
        => Assert.Empty(SecretDetectors.Find(line));

    /// <summary>
    /// Why: "warn" is what a project that says nothing gets, and it must never stop a render.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task By_default_the_subtitles_and_pictures_are_read_and_nothing_is_failed()
    {
        var entry = new SecretScanEntry();

        using var console = new ConsoleCapture();

        var (files, _) = await Scan.BesideAsync(
            Scan.Mode(entry.Mode), entry, [("film.vtt", [Address])], ["frames/step-01.png"], "en", _ => (new Reader(Address), null));

        Assert.Empty(files);
        Assert.Contains("film.vtt  visible e-mail address", console.Error);
        Assert.Contains("frames/step-01.png  visible e-mail address", console.Error);
        Assert.DoesNotContain(Address, console.Error);
    }

    /// <summary>
    /// Why: under "fail" the caller removes exactly the files that showed something.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Under_fail_the_files_that_showed_something_are_named()
    {
        var (files, report) = await Scan.BesideAsync(
            Scan.Fail, new SecretScanEntry(), [("film.vtt", [Address]), ("clean.vtt", ["Hello."])], ["step-01.png"], "en",
            _ => (new Reader("password: Hunter2-fake!"), null));

        Assert.Equal(["film.vtt", "step-01.png"], files);
        Assert.DoesNotContain("Hunter2-fake!", report);
    }

    /// <summary>
    /// Why: "fail" promises that nothing unread passes, and "warn" that a broken reader costs nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(Scan.Fail, 1)]
    [InlineData(Scan.Warn, 0)]
    public async Task A_picture_that_cannot_be_read_counts_only_under_fail(string mode, int named)
    {
        using var console = new ConsoleCapture();

        var (files, _) = await Scan.BesideAsync(
            mode, new SecretScanEntry(), [], ["step-01.png"], "en", _ => (new Reader(null), null));

        Assert.Equal(named, files.Count);
        Assert.Contains("could not be scanned for secrets", console.Error);
    }

    /// <summary>
    /// Why: the picture of a failed step is published by CI as readily as a film; the run's own error stays.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_picture_of_a_failed_step_is_read_and_only_warned_about()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && TextReaders.Languages() is { Count: > 0 }, "No OCR on this machine.");

        await File.WriteAllTextAsync(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["en"], "test": { "command": "none" }, "encoding": { "secretScan": { "mode": "fail" } } }""",
            TestContext.Current.CancellationToken);

        var workspace = Workspace.ForProject(root);
        var work = workspace.ArtifactsFor("a-story");
        var picture = Path.Combine(work, FailureDocument.ScreenshotFileName);

        Directory.CreateDirectory(work);
        // Not a picture: the reader's complaint shows it was handed this file.
        await File.WriteAllTextAsync(picture, "not a picture", TestContext.Current.CancellationToken);

        var scan = typeof(Cli.Commands.Render).GetMethod("ScanFailurePictureAsync", BindingFlags.NonPublic | BindingFlags.Static)!;

        using var console = new ConsoleCapture();

        await (Task)scan.Invoke(null, [workspace, "a-story", null])!;

        Assert.Contains(FailureDocument.ScreenshotFileName, console.Error);
        Assert.True(File.Exists(picture));
    }

    /// <summary>Reads one line off every picture, or fails when given none.</summary>
    private sealed class Reader(string? line) : ITextReader
    {
        public string Name => "a stand-in";

        public Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken)
            => line is null
                ? throw new InvalidOperationException("Cannot read.")
                : Task.FromResult<IReadOnlyList<string>>([line]);
    }
}
