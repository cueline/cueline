using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>A private key in text that arrives a line at a time.</summary>
public sealed class SecretLineByLineTests
{
    private const string Body = "MIIEowIBAAKCAQEAfakeKeyBodyLine";

    // Put together here, so that no whole key header stands in the source.
    private static string Begin(string kind) => $"-----BEGIN {kind}PRIVATE KEY-----";

    private static string End(string kind) => $"-----END {kind}PRIVATE KEY-----";

    private static string Shown(params string[] lines)
    {
        var hider = new SecretDetectors.LineByLine();

        return string.Join('\n', lines.Select(hider.Next).OfType<string>());
    }

    /// <summary>
    /// Why: given line by line, the middle of a key is a line like any other and would be shown.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("RSA ")]
    [InlineData("EC ")]
    [InlineData("OPENSSH ")]
    [InlineData("ENCRYPTED ")]
    [InlineData("")]
    public void A_key_of_every_kind_becomes_one_marker(string kind)
    {
        var shown = Shown("before", Begin(kind), Body + "1", Body + "2", "tail==", End(kind), "after");

        Assert.Equal($"before\n{SecretDetectors.Hidden}\nafter", shown);
    }

    /// <summary>
    /// Why: a key can start or end in the middle of a line; what is around it is output, what is in it is not.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Text_around_a_key_on_its_first_and_last_line_is_kept()
    {
        var shown = Shown("key: " + Begin("RSA ") + Body, Body, Body + End("RSA ") + " done", "after");

        Assert.Equal($"key: {SecretDetectors.Hidden}\n done\nafter", shown);
    }

    /// <summary>
    /// Why: a key printed on one line must be hidden, and must not swallow the lines after it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_key_on_one_line_is_hidden_and_the_next_line_is_shown()
    {
        var shown = Shown("a " + Begin("") + Body + End("") + " b", "after");

        Assert.Equal($"a {SecretDetectors.Hidden} b\nafter", shown);
    }

    /// <summary>
    /// Why: output cut off in the middle of a key has no END to wait for.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_key_that_never_ends_stays_hidden_to_the_end()
    {
        var shown = Shown("before", Begin("EC "), Body, "ok", "more");

        Assert.Equal($"before\n{SecretDetectors.Hidden}", shown);
    }

    /// <summary>
    /// Why: once one key has ended, the next one must be noticed again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_second_key_after_the_first_is_hidden_too()
    {
        var shown = Shown(
            Begin("RSA "), Body, End("RSA ") + " " + Begin("EC "), Body, End("EC "), "between", Begin("OPENSSH "), Body, End("OPENSSH "), "after");

        Assert.DoesNotContain(Body, shown, StringComparison.Ordinal);
        Assert.Contains("between", shown, StringComparison.Ordinal);
        Assert.EndsWith("after", shown, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a second key may open on the very line where a whole one ended; its lines must not be shown.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_key_opened_on_the_line_of_a_whole_key_is_hidden_too()
    {
        var shown = Shown(Begin("RSA ") + Body + End("RSA ") + " " + Begin("EC "), Body + "1", Body + "2", End("EC "), "after");

        Assert.DoesNotContain(Body, shown, StringComparison.Ordinal);
        Assert.EndsWith("after", shown, StringComparison.Ordinal);
    }
}
