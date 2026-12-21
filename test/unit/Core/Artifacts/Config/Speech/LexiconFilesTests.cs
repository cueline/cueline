using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// Why: one pronunciation dictionary shared by many projects must merge in a fixed order — files in
/// list order, the project's own lexicon last — and must fail loudly when a listed file is wrong.
/// </summary>
public sealed class LexiconFilesTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly string root;

    public LexiconFilesTests()
    {
        root = Path.Combine(temp, "project");
        Directory.CreateDirectory(root);
    }

    public void Dispose() => temp.Dispose();

    [Fact]
    public void A_later_file_overrides_an_earlier_one_and_the_project_overrides_both()
    {
        Write("a.json", """{ "pl": { "Vexo": "Weksa", "NIP": "nip a", "Only A": "x" } }""");
        Write("b.json", """{ "pl": { "Vexo": "Wekso", "NIP": "nip b" } }""");

        var config = new ProjectConfig
        {
            LexiconFiles = ["a.json", "b.json"],
            Lexicon = new() { ["pl"] = new() { ["NIP"] = new LexiconEntry { Spell = true } } },
        };

        var pl = LexiconFiles.Merge(config, root)["pl"];

        Assert.Equal("Wekso", pl["Vexo"].Say);
        Assert.True(pl["NIP"].Spell);
        Assert.Equal("x", pl["Only A"].Say);
    }

    [Fact]
    public void Each_headword_names_the_file_that_won_and_the_project_is_cueline_json()
    {
        Write("a.json", """{ "pl": { "Vexo": "Weksa", "Grux": "Gruks" } }""");
        Write("b.json", """{ "pl": { "Vexo": "Wekso" } }""");

        var config = new ProjectConfig
        {
            LexiconFiles = ["a.json", "b.json"],
            Lexicon = new() { ["pl"] = new() { ["NIP"] = new LexiconEntry { Spell = true } } },
        };

        var origins = LexiconFiles.Origins(config, root);

        Assert.Equal(Path.Combine(root, "b.json"), origins[("pl", "Vexo")]);
        Assert.Equal(Path.Combine(root, "a.json"), origins[("pl", "Grux")]);
        Assert.Equal("cueline.json", origins[("pl", "NIP")]);
    }

    [Fact]
    public void Headwords_are_compared_with_case()
    {
        Write("a.json", """{ "en": { "vexo": "low", "VEXO": "up" } }""");

        var en = LexiconFiles.Merge(new ProjectConfig { LexiconFiles = ["a.json"] }, root)["en"];

        Assert.Equal("low", en["vexo"].Say);
        Assert.Equal("up", en["VEXO"].Say);
    }

    [Fact]
    public void The_project_replaces_a_shared_headword_written_in_another_case_and_names_itself()
    {
        Write("a.json", """{ "pl": { "Zorbic": "Zorbik", "MEPS": "Meps" } }""");

        var config = new ProjectConfig
        {
            LexiconFiles = ["a.json"],
            Lexicon = new() { ["pl"] = new() { ["zorbic"] = new LexiconEntry { Say = "zorbic" } } },
        };

        var pl = LexiconFiles.Merge(config, root)["pl"];
        var origins = LexiconFiles.Origins(config, root);

        Assert.Equal(["MEPS", "zorbic"], pl.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("zorbic", pl["zorbic"].Say);
        Assert.Equal("cueline.json", origins[("pl", "zorbic")]);
        Assert.False(origins.ContainsKey(("pl", "Zorbic")));
    }

    [Fact]
    public void A_headword_that_matches_case_keeps_and_is_kept_beside_another_case()
    {
        Write("a.json", """{ "pl": { "NIP": { "spell": true }, "Grux": "Gruks" } }""");

        var config = new ProjectConfig
        {
            LexiconFiles = ["a.json"],
            Lexicon = new()
            {
                ["pl"] = new()
                {
                    ["nip"] = new LexiconEntry { Say = "nip" },
                    ["GRUX"] = new LexiconEntry { Say = "gie er u iks", MatchCase = true },
                },
            },
        };

        var pl = LexiconFiles.Merge(config, root)["pl"];

        Assert.True(pl["NIP"].Spell);
        Assert.Equal("nip", pl["nip"].Say);
        Assert.Equal("Gruks", pl["Grux"].Say);
        Assert.Equal("gie er u iks", pl["GRUX"].Say);
    }

    [Fact]
    public void A_relative_path_starts_at_the_project_and_a_dollar_key_is_ignored()
    {
        Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(root)!, "shared"));
        File.WriteAllText(
            Path.Combine(Path.GetDirectoryName(root)!, "shared", "lexicon.json"),
            "{ // comment\n \"$schema\": \"x\", \"$comment\": \"y\",\n \"pl\": { \"Vexo\": { \"say\": \"Wekso\", }, },\n }");

        var merged = LexiconFiles.Merge(new ProjectConfig { LexiconFiles = ["../shared/lexicon.json"] }, root);

        Assert.Equal(["pl"], merged.Keys);
        Assert.Equal("Wekso", merged["pl"]["Vexo"].Say);
    }

    [Fact]
    public void A_tilde_is_the_profile_folder_and_environment_variables_are_expanded()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Assert.Equal(Path.Combine(profile, ".cueline", "lexicon.json"), LexiconFiles.Resolve("~/.cueline/lexicon.json", root));
        Assert.Equal(Path.Combine(profile, "l.json"), LexiconFiles.Resolve("~\\l.json", root));

        Environment.SetEnvironmentVariable("SHARED_LEXICON_TEST_DIR", root);

        try
        {
            Assert.Equal(Path.Combine(root, "e.json"), LexiconFiles.Resolve("%SHARED_LEXICON_TEST_DIR%/e.json", root));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SHARED_LEXICON_TEST_DIR", null);
        }
    }

    [Fact]
    public void A_missing_or_invalid_file_names_the_key_and_both_paths()
    {
        Write("bad.json", "[1, 2]");

        foreach (var written in new[] { "missing.json", "bad.json" })
        {
            var error = Assert.Throws<ProjectConfigException>(
                () => LexiconFiles.Merge(new ProjectConfig { LexiconFiles = [written] }, root));

            Assert.Contains("lexiconFiles", error.Message, StringComparison.Ordinal);
            Assert.Contains($"'{written}'", error.Message, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(root, written), error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Reads_the_list_from_cueline_json()
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "lexiconFiles": ["a.json"] }""");

        Assert.Equal(["a.json"], ProjectConfig.Load(root).LexiconFiles);
    }

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(root, name), content);
}
