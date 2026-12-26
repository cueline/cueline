using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Mcp;

namespace Cueline.Tests;

/// <summary>
/// A language as the command line takes it — typed into cueline init, given to an MCP tool — under the
/// one BCP 47 rule: any spelling in, the canonical form written to cueline.json and passed on.
/// </summary>
public sealed class LanguageInputTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public LanguageInputTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: a person types <c>pt_br</c> or <c>EN</c>; the wizard keeps each language once, in the form
    /// BCP 47 writes, and refuses the whole answer when one code is not a language.
    /// </summary>
    [Theory]
    [InlineData("en", new[] { "en" })]
    [InlineData("EN", new[] { "en" })]
    [InlineData("pl, en-GB", new[] { "pl", "en-GB" })]
    [InlineData("pt_br, PT-BR; pt-br en", new[] { "pt-BR", "en" })]
    [InlineData("zh_hant_tw", new[] { "zh-Hant-TW" })]
    [InlineData("", null)]
    [InlineData(" , ", null)]
    [InlineData("en, english", null)]
    [InlineData("en-", null)]
    public void The_wizard_reads_the_languages_typed(string answer, string[]? expected)
        => Assert.Equal(expected, InitWizard.Languages(answer));

    /// <summary>Why: what the wizard is told reaches cueline.json in the canonical form, for the languages and the voices alike.</summary>
    [Fact]
    public void The_wizard_writes_the_canonical_form()
    {
        var folder = Path.Combine(root, "films");
        Directory.CreateDirectory(folder);
        var answers = string.Join('\n', "", "", "", "", "pt_br, EN") + string.Concat(Enumerable.Repeat("\n", 20));

        var exit = Init.Start(folder, null, null, null, yes: false, new Terminal(new StringReader(answers), new StringWriter(), interactive: true));
        var config = ProjectConfig.Load(folder);

        Assert.Equal(0, exit);
        Assert.Equal(["pt-BR", "en"], config.Languages);
        Assert.Equal(["en", "pt-BR"], config.Voices.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Why: a language given on the command line (--lang, --sample) is read by the same rule as one
    /// in cueline.json; one that is not a language code stops the command with the option named.
    /// </summary>
    [Theory]
    [InlineData("pt_br", "pt-BR")]
    [InlineData("EN", "en")]
    [InlineData("en-GB", "en-GB")]
    public void A_flag_takes_any_spelling(string given, string canonical)
    {
        Assert.Equal(canonical, Arguments.Language(["--lang", given], "--lang"));
        Assert.Equal(canonical, Arguments.Language(["--sample", given, "--voice", "v"], "--sample"));
        Assert.Null(Arguments.Language(["--engine", "piper"], "--lang"));
    }

    /// <summary>Why: a typo in --lang is caught where it is typed, not as a film that is never found.</summary>
    [Fact]
    public void A_flag_refuses_what_is_not_a_language()
    {
        var error = Assert.Throws<CuelineException>(() => Arguments.Language(["--lang", "english"], "--lang"));

        Assert.Contains("--lang english: 'english' is not a language code", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: cueline init --languages is the wizard's question as a flag: the canonical form reaches
    /// cueline.json, a --voice names its language in any spelling, and a code that is not one stops
    /// before anything is written.
    /// </summary>
    [Fact]
    public void Init_flags_write_the_canonical_form()
    {
        var folder = Path.Combine(root, "flags");
        var refused = Path.Combine(root, "refused");

        Assert.Equal(0, Init.Run(folder, languages: "DE_de, EN", output: new StringWriter(), flags: new InitFlags { Voices = ["de-de=azure:de-DE-KatjaNeural"] }));
        Assert.Throws<CuelineException>(() => Init.Run(refused, languages: "en, english", output: new StringWriter()));

        var config = ProjectConfig.Load(folder);

        Assert.Equal(["de-DE", "en"], config.Languages);
        Assert.Equal(new VoiceEntry("azure", "de-DE-KatjaNeural"), config.Voices["de-DE"]);
        Assert.False(Directory.Exists(refused) && Directory.EnumerateFileSystemEntries(refused).Any());
    }

    /// <summary>Why: an agent's create_project gets the same rule as a person's wizard, and cueline.json the canonical form.</summary>
    [Fact]
    public async Task Create_project_writes_the_canonical_form()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(root, films: Path.Combine(root, BeginnerTools.DefaultFolder)));

        var made = await mcp.CallAsync("create_project", new() { ["languages"] = "DE_de, EN" });
        var wrong = await mcp.CallAsync("create_project", new() { ["languages"] = "en GB-x" });

        Assert.False(made.IsError ?? false, McpHarness.Text(made));
        Assert.Equal(["de-DE", "en"], ProjectConfig.Load(Path.Combine(root, BeginnerTools.DefaultFolder)).Languages);
        Assert.True(wrong.IsError);
    }

    /// <summary>
    /// Why: a tool takes a language in any spelling and uses its canonical form, the form cueline.json
    /// is read in, whatever spelling the file uses.
    /// </summary>
    [Theory]
    [InlineData("PL", "pl")]
    [InlineData("pt_BR", "pt-BR")]
    [InlineData("de-de", "de-DE")]
    public async Task A_tool_takes_any_spelling(string given, string used)
    {
        File.WriteAllText(Path.Combine(root, "cueline.json"), """{ "languages": ["en", "pl", "pt-br"], "paths": { "films": "films" } }""");

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        var guide = await mcp.CallAsync("read_guide", new() { ["slug"] = "a-story", ["language"] = given });

        Assert.True(guide.IsError);
        Assert.Contains($"There is no guide for 'a-story' in '{used}'", McpHarness.Text(guide), StringComparison.Ordinal);
    }

    /// <summary>Why: a tool still refuses what is not a language code, before anything is opened.</summary>
    [Theory]
    [InlineData("pt-")]
    [InlineData("english")]
    [InlineData("en GB")]
    public async Task A_tool_refuses_what_is_not_a_language(string given)
    {
        File.WriteAllText(Path.Combine(root, "cueline.json"), """{ "languages": ["en"] }""");

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        var guide = await mcp.CallAsync("read_guide", new() { ["slug"] = "a-story", ["language"] = given });

        Assert.True(guide.IsError);
        Assert.Contains("not a language tag", McpHarness.Text(guide), StringComparison.Ordinal);
    }
}
