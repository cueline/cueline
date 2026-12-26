using Cueline.Cli.Installers;

namespace Cueline.Tests;

/// <summary>Voices come from one fixed commit of the voice repository, never from a branch that moves.</summary>
public sealed class PiperFixedRevisionTests
{
    /// <summary>
    /// Why: hashes taken from a moving branch come from the same place as the file, so a replaced file would pass the check.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_voice_that_is_not_pinned_is_read_at_the_pinned_commit()
    {
        const string folder = "pl/pl_PL/bass/high";
        var oid = new string('0', 40);
        var http = new FakeHttp()
            .Answer(System.Net.HttpStatusCode.OK, $$"""{ "pl_PL-bass-high": { "files": { "{{folder}}/pl_PL-bass-high.onnx": {} } } }""")
            .Answer(System.Net.HttpStatusCode.OK, $$"""
                [ { "path": "{{folder}}/pl_PL-bass-high.onnx", "oid": "{{oid}}" },
                  { "path": "{{folder}}/pl_PL-bass-high.onnx.json", "oid": "{{oid}}" } ]
                """);

        var (revision, files) = await Piper.FilesAsync(http.Client, "pl_PL-bass-high", TestContext.Current.CancellationToken);

        Assert.Equal(Piper.PinnedRevision, revision);
        Assert.Matches("^[0-9a-f]{40}$", revision);
        Assert.Equal(2, files.Count);
        Assert.All(http.Requests, r => Assert.Contains(revision, r.Uri.AbsolutePath, StringComparison.Ordinal));
    }
}
