using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>Every place that names the built-in speech engines names all of them, from one list.</summary>
public sealed class EngineListTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: openai was built in while the help, the scaffold's README and its cueline.json still said
    /// "four engines" — a new engine has to reach every place a person reads about them.
    /// </summary>
    [Fact]
    public void The_help_the_readme_and_the_config_name_every_built_in_engine()
    {
        var options = new InitFlags { Engine = "openai" }.ApplyTo(new InitOptions());
        var readme = Templates.ReadmeFor(options);
        var config = Templates.ConfigFor(options);

        Assert.All(VoiceChoices.Engines, engine =>
        {
            Assert.Contains(engine.Name, CommandLine.Help, StringComparison.Ordinal);
            Assert.Contains($"`{engine.Name}`", readme, StringComparison.Ordinal);
            Assert.Contains(engine.Name, config, StringComparison.Ordinal);
        });

        Assert.Contains("CUELINE_OPENAI_API_KEY", readme, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the windows voices are free and need no account, so choosing them must not ask for a key.
    /// </summary>
    [Fact]
    public void The_windows_engine_is_offered_with_a_voice_and_no_key()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Shop.Tests.csproj"), InitExistingTests.DotnetNewXunit);

        var output = new StringWriter();
        var flags = new InitFlags { DryRun = true, Engine = "windows" };

        Assert.Equal(0, Init.Start(root, null, null, null, yes: false, new Terminal(new StringReader(string.Empty), output, interactive: false), flags: flags));

        Assert.Contains(VoiceChoices.Engines, e => e.Name == "windows");
        Assert.Contains("Zira (windows)", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("an account and a key", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: adding Cueline to a project with a paid voice printed the note about keys twice, and named
    /// engines nobody chose. It is said once, for the engines chosen.
    /// </summary>
    [Fact]
    public void Adding_with_a_paid_voice_says_once_that_it_needs_a_key()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Shop.Tests.csproj"), InitExistingTests.DotnetNewXunit);

        var output = new StringWriter();
        var flags = new InitFlags { DryRun = true, Engine = "azure" };

        Assert.Equal(0, Init.Start(root, null, null, null, yes: false, new Terminal(new StringReader(string.Empty), output, interactive: false), flags: flags));

        var notes = output.ToString().Split('\n').Where(l => l.Contains("an account and a key", StringComparison.Ordinal)).ToList();

        Assert.Equal("  note         azure needs an account and a key; cueline doctor says what is missing", Assert.Single(notes).TrimEnd('\r'));
    }
}
