using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Mcp;
using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>
/// A secret in an exception or in test output is hidden wherever Cueline repeats it: failure.json, the
/// console and the MCP server's answers. The key is made up.
/// </summary>
public sealed class FailureTextMaskingTests : IDisposable
{
    private const string Key = "sk_0123456789abcdef0123456789abcdef";

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public FailureTextMaskingTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    /// <summary>
    /// Why: an exception's message would carry a password into failure.json, which is handed on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Failure_json_hides_a_secret_from_the_exception_message()
    {
        var failure = FailureFile.Describe(
            new InvalidOperationException($"Sign-in with {Key} was refused."), "a-story", "en", "record", screenshot: null);

        Assert.Equal($"Sign-in with {SecretDetectors.Hidden} was refused.", failure.Message);
    }

    /// <summary>
    /// Why: tests in another language write failure.json themselves, unmasked.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_console_note_and_the_mcp_failure_hide_what_another_language_wrote()
    {
        await File.WriteAllTextAsync(
            Path.Combine(root, FailureFile.FileName),
            $$"""
            { "cueline": "0.1", "slug": "a-story", "run": "record", "position": 1, "kind": "action", "exception": "Error",
              "message": "refused {{Key}}", "locator": "getByText('{{Key}}')", "source": [] }
            """,
            TestContext.Current.CancellationToken);

        var note = ContractRunner.FailureNote(root, language: null);
        var answer = RenderFailure.From(FailureFile.TryRead(root)!, root);

        Assert.DoesNotContain(Key, note);
        Assert.Contains(SecretDetectors.Hidden, note);
        Assert.Equal($"refused {SecretDetectors.Hidden}", answer.Message);
        Assert.Equal($"getByText('{SecretDetectors.Hidden}')", answer.Locator);
    }

    /// <summary>
    /// Why: what a test prints would hand a secret to the agent reading the answer.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Test_output_in_an_mcp_answer_hides_a_secret()
    {
        var output = $"cueline: the story did not play, key {Key}\n";
        var run = new ChildResult(1, output, output, false, TimeSpan.Zero);

        foreach (var said in new[] { run.Tail(5), CuelineTools.Output(run).Output, CuelineTools.Error(run) })
        {
            Assert.DoesNotContain(Key, said);
            Assert.Contains(SecretDetectors.Hidden, said);
        }
    }
    /// <summary>
    /// Why: the last lines of an output can start in the middle of a private key, past the line that says it is one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_tail_that_starts_inside_a_private_key_is_hidden()
    {
        const string Body = "MIIEowIBAAKCAQEAfakeKeyBodyLine";
        var output = $"-----BEGIN {"EC"} PRIVATE KEY-----\n{Body}\n{Body}\n{Body}\n-----END {"EC"} PRIVATE KEY-----\nthe end\n";

        var tail = new ChildResult(1, output, output, false, TimeSpan.Zero).Tail(3);

        Assert.DoesNotContain(Body, tail, StringComparison.Ordinal);
        Assert.Contains(SecretDetectors.Hidden, tail, StringComparison.Ordinal);
        Assert.EndsWith("the end", tail, StringComparison.Ordinal);
    }
}
