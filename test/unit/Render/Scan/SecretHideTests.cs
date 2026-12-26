using System.Security.Cryptography;

using Cueline.Cli;
using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>What is hidden in text that lands in a file or on the console.</summary>
public sealed class SecretHideTests
{
    /// <summary>
    /// Why: a password or a key named by its label would be shown in a message or a log.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("""{"password":"Tajne-Haslo1"}""", "Tajne-Haslo1")]
    [InlineData("""{"token":"q7Xk2Lm9Vb4Nc8Zr1Tw6Hy3Pd5"}""", "q7Xk2Lm9Vb4")]
    [InlineData("""{ "token": "kR3_vXw9-TqLm2ZpN8sJd4HfYb6GcAe1UoIi5rSt7Qk" }""", "vXw9")]
    [InlineData("DB_PASSWORD=Tajne-Haslo1", "Tajne-Haslo1")]
    [InlineData("access_token=Xy7Kd93mQpL", "Xy7Kd93mQpL")]
    [InlineData("tool --password Tajne-Haslo1 --verbose", "Tajne-Haslo1")]
    [InlineData("password: P@ssw0rd@contoso-demo.net", "contoso")]
    [InlineData("Authorization: Bearer abcDEF123456ghiJKL789xyz", "abcDEF123456")]
    public void Hides_a_secret_after_its_label(string line, string secret)
    {
        var hidden = SecretDetectors.Hide(line);

        Assert.DoesNotContain(secret, hidden, StringComparison.Ordinal);
        Assert.Contains(SecretDetectors.Hidden, hidden, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: .md and .zip are domains too; a picture's file name is not an address.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("jan@firma-testowa.md", true)]
    [InlineData("jan@firma-testowa.zip", true)]
    [InlineData("frames/st@p-01.png", false)]
    public void Hides_an_address_but_not_a_picture_name(string text, bool hidden)
        => Assert.Equal(hidden, SecretDetectors.Hide(text) != text);

    /// <summary>
    /// Why: a test command's output would reach the console and CI logs with its secrets.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_test_commands_output_is_hidden_line_by_line()
    {
        using var from = new StreamReader(new MemoryStream("ok\nDB_PASSWORD=Tajne-Haslo1\n"u8.ToArray()));
        var to = new StringWriter();

        await ContractRunner.CopyAsync(from, to);

        Assert.DoesNotContain("Tajne", to.ToString(), StringComparison.Ordinal);
        Assert.Contains("ok", to.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an OpenAI, Anthropic or OpenRouter key would be shown in a message or a log.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("sk-", 48, false)]
    [InlineData("sk-proj-", 60, true)]
    [InlineData("sk-svcacct-", 60, true)]
    [InlineData("sk-admin-", 60, true)]
    [InlineData("sk-ant-api03-", 90, true)]
    [InlineData("sk-ant-admin01-", 90, true)]
    [InlineData("sk-or-v1-", 64, false)]
    public void Hides_an_sk_key(string prefix, int length, bool punctuated)
    {
        var alphabet = prefix == "sk-or-v1-" ? "0123456789abcdef" : Alphanumeric;
        var body = RandomNumberGenerator.GetString(alphabet, length);

        if (punctuated)
            body = body[..10] + "_" + body[11..20] + "-" + body[21..];

        Assert.Equal($"used {SecretDetectors.Hidden} here", SecretDetectors.Hide($"used {prefix}{body} here"));
    }

    /// <summary>
    /// Why: a name that only starts like a key would be blanked out of a message.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_what_only_looks_like_an_sk_key()
    {
        // Two slashes keep the random-looking-string rule out of it: only the sk- rule is in question.
        var task = "tests/e2e/task-" + RandomNumberGenerator.GetString(Alphanumeric, 24);

        Assert.All(new[] { "sk-learn", "sk-proj-short", task }, text => Assert.Equal(text, SecretDetectors.Hide(text)));
    }

    /// <summary>
    /// Why: a password typed by a test has no label in Playwright's call log and would be kept.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("""locator.fill("s3cret")""", """locator.fill("[hidden]")""")]
    [InlineData("""page.fill('#x', "va\"lue")""", """page.fill('#x', "[hidden]")""")]
    [InlineData("""fill('it\'s')""", """fill('[hidden]')""")]
    [InlineData("""locator.type("s3cret")""", """locator.type("[hidden]")""")]
    [InlineData("""keyboard.type("s3cret")""", """keyboard.type("[hidden]")""")]
    [InlineData("""locator.pressSequentially("s3cret")""", """locator.pressSequentially("[hidden]")""")]
    [InlineData("""keyboard.insertText('x y')""", """keyboard.insertText('[hidden]')""")]
    [InlineData("""page.fill('#x','v',{timeout:5})""", """page.fill('#x','[hidden]',{timeout:5})""")]
    [InlineData("""fill("")""", """fill("")""")]
    [InlineData("  - waiting for locator('#pass')", "  - waiting for locator('#pass')")]
    public void Hides_what_was_typed_and_keeps_the_call(string line, string expected)
        => Assert.Equal(expected, SecretDetectors.Hide(line));

    private const string Alphanumeric = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
}
