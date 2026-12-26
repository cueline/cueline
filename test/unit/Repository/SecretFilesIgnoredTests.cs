namespace Cueline.Tests;

public sealed class SecretFilesIgnoredTests
{
    /// <summary>
    /// Why: the repository is public; a local file of keys or a signing key would go into a commit.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Git_ignores_the_files_that_hold_secrets()
    {
        var lines = File.ReadAllLines(Path.Combine(SourceTree.Root, ".gitignore")).Select(l => l.Trim()).ToList();

        Assert.All(new[] { ".env", ".env.*", "*.pfx", "*.pem", "*.key", "*.snk" }, pattern =>
        {
            Assert.Contains(pattern, lines);
            Assert.DoesNotContain("!" + pattern, lines);
        });
    }
}
