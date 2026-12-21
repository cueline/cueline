using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>
/// cueline.json as one film sees it: the file, then the story's line, then its [CuelineSetting]s,
/// then the variant being cut — one mechanism, with one set of rules for what each layer may change.
/// </summary>
public sealed class ConfigLayersTests : IDisposable
{
    private readonly TempFolder root = new();

    private static readonly JsonSerializerOptions Compare = new() { WriteIndented = false };

    /// <summary>
    /// Why: the one rule every layer follows — objects are merged key by key all the way down, a list
    /// or a value replaces what was there, and an explicit null switches a setting off. A line that
    /// changes the watermark's opacity must keep its file, and a list of formats must not be added to.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Merges_objects_key_by_key_and_replaces_lists_values_and_nulls()
    {
        var target = ConfigLayers.Parse("""
            {
              "look": { "watermark": { "file": "logo.png", "opacity": 0.7 }, "outro": { "seconds": 3 } },
              "encoding": { "formats": ["vertical", "square"], "crf": 18 }
            }
            """);
        var overlay = ConfigLayers.Parse("""
            {
              "Look": { "Watermark": { "opacity": 0.4 }, "outro": null },
              "encoding": { "formats": ["square"] }
            }
            """);

        ConfigLayers.Merge(target, overlay);

        Assert.Equal("logo.png", (string?)target["look"]!["watermark"]!["file"]);
        Assert.Equal(0.4, (double)target["look"]!["watermark"]!["opacity"]!);
        Assert.True(((JsonObject)target["look"]!).ContainsKey("outro"));
        Assert.Null(target["look"]!["outro"]);
        Assert.Equal("""["square"]""", target["encoding"]!["formats"]!.ToJsonString());
        Assert.Equal(18, (int)target["encoding"]!["crf"]!);

        // Merged into the key the file already had, not added beside it in another case.
        Assert.Single(target, p => string.Equals(p.Key, "look", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Why: backward compatibility. A project that changed nothing in cueline.json — no lines, no
    /// variants, no settings on its stories — must be read exactly as before, so every film it has
    /// ever made comes out the same.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_project_without_layers_reads_exactly_as_before()
    {
        Write("""
            {
              // A comment and a trailing comma, both allowed.
              "languages": ["en", "pl"],
              "voices": { "pl": { "engine": "piper", "voice": "pl.onnx" } },
              "look": { "watermark": { "file": "logo.png" }, "highlight": "outline", "bumper": { "seconds": 2 } },
              "encoding": { "crf": null, "formats": ["vertical"] },
            }
            """);

        var before = JsonSerializer.Serialize(ProjectConfig.Load(root), Compare);

        Assert.Equal(before, JsonSerializer.Serialize(ProjectConfig.LoadFor(root, ConfigScope.None), Compare));
        Assert.Equal(before, JsonSerializer.Serialize(ProjectConfig.LoadFor(root, new ConfigScope()), Compare));

        // And a project with no file at all still gets the defaults.
        var empty = Path.Combine(root, "empty");
        Directory.CreateDirectory(empty);

        Assert.Equal(
            JsonSerializer.Serialize(new ProjectConfig(), Compare),
            JsonSerializer.Serialize(ProjectConfig.LoadFor(empty, ConfigScope.None), Compare));
    }

    /// <summary>
    /// Why: the order of the layers is the agreed one — cueline.json, then the line, then the story's
    /// own settings, then the variant — so the variant has the last word on how it is cut and the
    /// story the last word on its own film. Each layer changes only what it names.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lays_the_line_then_the_settings_then_the_variant_over_the_file()
    {
        Write("""
            {
              "look": { "watermark": { "file": "file.png", "opacity": 0.7, "position": "top-left" } },
              "lines": {
                "admin": { "look": { "watermark": { "file": "line.png", "opacity": 0.6 } }, "paragraphPauseMs": 500 }
              },
              "variants": {
                "short": { "look": { "watermark": { "opacity": 0.2 } } }
              }
            }
            """);

        var settings = new Dictionary<string, string?> { ["look.watermark.opacity"] = "0.5", ["look.watermark.marginPx"] = "10" };

        var line = ProjectConfig.LoadFor(root, new ConfigScope("admin"));
        var story = ProjectConfig.LoadFor(root, new ConfigScope("admin", settings));
        var variant = ProjectConfig.LoadFor(root, new ConfigScope("admin", settings, "short"));

        Assert.Equal(("line.png", 0.6, "top-left"), (line.Look.Watermark!.File, line.Look.Watermark.Opacity, line.Look.Watermark.Position));
        Assert.Equal(500, line.ParagraphPauseMs);
        Assert.Equal((0.5, 10), (story.Look.Watermark!.Opacity, story.Look.Watermark.MarginPx));
        Assert.Equal(("line.png", 0.2, 10), (variant.Look.Watermark!.File, variant.Look.Watermark.Opacity, variant.Look.Watermark.MarginPx));

        // The file itself is untouched by all of it.
        Assert.Equal(0.7, ProjectConfig.Load(root).Look.Watermark!.Opacity);
    }

    /// <summary>
    /// Why: a story that names no line is in the line marked "default": true; with no line marked, it
    /// gets the file as it stands — as every story did before lines existed. Two lines marked default
    /// would make which one a guess, so that is an error.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_without_a_line_is_in_the_default_line_or_in_none()
    {
        Write("""{ "paragraphPauseMs": 400, "lines": { "a": { "paragraphPauseMs": 100 }, "b": { "default": true, "paragraphPauseMs": 200 } } }""");

        Assert.Equal(200, ProjectConfig.LoadFor(root, ConfigScope.None).ParagraphPauseMs);
        Assert.Equal(100, ProjectConfig.LoadFor(root, new ConfigScope("a")).ParagraphPauseMs);
        Assert.Equal("b", FilmLines.Resolve(ProjectConfig.Load(root), null));

        Write("""{ "paragraphPauseMs": 400, "lines": { "a": { "paragraphPauseMs": 100 } } }""");

        Assert.Equal(400, ProjectConfig.LoadFor(root, ConfigScope.None).ParagraphPauseMs);
        Assert.Null(FilmLines.Resolve(ProjectConfig.Load(root), null));

        Write("""{ "lines": { "a": { "default": true }, "b": { "default": true } } }""");

        var error = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, ConfigScope.None));
        Assert.Contains("\"a\" and \"b\"", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story that names a line or a render that names a variant the project does not have must
    /// stop with the names it does have — and the likely one, for a typo — never fall back to the file
    /// and make a film nobody asked for.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_unknown_line_or_variant_is_an_error_that_names_the_ones_there_are()
    {
        Write("""{ "lines": { "admin": {}, "customer": {} }, "variants": { "short": {} } }""");

        var line = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope("admim")));
        Assert.Contains("\"admim\"", line.Message, StringComparison.Ordinal);
        Assert.Contains("Did you mean \"admin\"?", line.Message, StringComparison.Ordinal);
        Assert.Contains("admin, customer", line.Message, StringComparison.Ordinal);

        var variant = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope(Variant: "shrt")));
        Assert.Contains("Did you mean \"short\"?", variant.Message, StringComparison.Ordinal);

        Write("{}");

        var none = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope("admin")));
        Assert.Contains("no \"lines\"", none.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a variant is cut from the same recording, so it may change only what the cut reads. A key
    /// read while recording (the highlight, the voices, the picture's size) in a variant would make a
    /// film that does not match its recording; it has to be refused, naming the key, while the cut's
    /// own keys in the same section pass.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_variant_may_change_only_what_the_cut_reads()
    {
        Write("""
            {
              "variants": {
                "fine": {
                  "look": { "watermark": null, "opening": { "video": "intro.mp4" }, "poster": { "at": 1 } },
                  "encoding": { "formats": ["square"] },
                  "paths": { "film": "{slug}/{lang}/{slug}-{lang}-short" }
                },
                "recorded": { "look": { "watermark": null, "highlight": "outline" }, "capture": { "width": 1280 } },
                "project": { "brand": { "name": "Acme" } }
              }
            }
            """);

        var fine = ProjectConfig.LoadFor(root, new ConfigScope(Variant: "fine"));
        Assert.Null(fine.Look.Watermark);
        Assert.Equal("intro.mp4", fine.Look.Opening!.Video);
        Assert.Equal(["square"], fine.Encoding.Formats);

        var recorded = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope(Variant: "recorded")));
        Assert.Contains("\"look.highlight\" in variant \"recorded\"", recorded.Message, StringComparison.Ordinal);
        Assert.Contains("\"capture\" in variant \"recorded\"", recorded.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("look.watermark", recorded.Message, StringComparison.Ordinal);

        var project = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope(Variant: "project")));
        Assert.Contains("\"brand\" in variant \"project\"", project.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a line may change anything a film can differ by, and "meta" too — but not where the cache
    /// is, the variants, the index or anything else that is one for the whole project. A misspelt key
    /// inside a line is an error with a suggestion, since nothing else would ever notice it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_line_may_not_change_what_is_one_for_the_whole_project()
    {
        Write("""
            {
              "lines": {
                "ok": { "languages": ["pl"], "meta": { "category": { "required": true } }, "look": { "highlight": "none" } },
                "global": { "paths": { "cache": "elsewhere" }, "index": { "search": false } },
                "typo": { "look": { "higlight": "none" } }
              }
            }
            """);

        var ok = ProjectConfig.LoadFor(root, new ConfigScope("ok"));
        Assert.Equal(["pl"], ok.Languages);
        Assert.True(ok.Meta["category"].Required);

        var global = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope("global")));
        Assert.Contains("\"paths.cache\" in line \"global\"", global.Message, StringComparison.Ordinal);
        Assert.Contains("\"index\" in line \"global\"", global.Message, StringComparison.Ordinal);

        var typo = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope("typo")));
        Assert.Contains("\"look.higlight\"", typo.Message, StringComparison.Ordinal);
        Assert.Contains("Did you mean \"look.highlight\"?", typo.Message, StringComparison.Ordinal);

        // Doctor sees every problem of every line at once.
        var problems = ConfigLayers.Problems(ConfigLayers.Read(Path.Combine(root, ProjectConfig.FileName))!);
        Assert.Equal(3, problems.Count);
    }

    /// <summary>
    /// Why: [CuelineSetting] takes its value as text, and the text has to be read the way the key is —
    /// a number for a number, a switch for a switch, JSON for an object, the text itself for a string,
    /// null to switch a setting off — or the film would be cut with a string where a number belongs.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_setting_is_read_the_way_its_key_is()
    {
        Assert.Equal(0.4, (double)ConfigLayers.ParseSetting("look.watermark.opacity", "0.4")!, 3);
        Assert.Equal(JsonValueKind.Number, ConfigLayers.ParseSetting("capture.width", "1280")!.GetValueKind());
        Assert.Equal(JsonValueKind.True, ConfigLayers.ParseSetting("guide.html", "true")!.GetValueKind());
        Assert.Equal(JsonValueKind.String, ConfigLayers.ParseSetting("look.highlight", "0.5")!.GetValueKind());
        Assert.Equal(JsonValueKind.Array, ConfigLayers.ParseSetting("encoding.formats", """["square"]""")!.GetValueKind());
        Assert.Equal(2.0, (double)ConfigLayers.ParseSetting("look.bumper", """{ "seconds": 2 }""")!["seconds"]!);
        Assert.Equal("-8%", ConfigLayers.ParseSetting("voices.pl.rate", "-8%")!.GetValue<string>());
        Assert.Null(ConfigLayers.ParseSetting("look.watermark", null));

        Assert.Contains("is a number", Assert.Throws<ProjectConfigException>(() => ConfigLayers.ParseSetting("capture.width", "wide")).Message, StringComparison.Ordinal);
        Assert.Contains("true or false", Assert.Throws<ProjectConfigException>(() => ConfigLayers.ParseSetting("guide.html", "yes")).Message, StringComparison.Ordinal);
        Assert.Contains("takes JSON", Assert.Throws<ProjectConfigException>(() => ConfigLayers.ParseSetting("look.bumper", "{ seconds")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story may set only what may differ from film to film. A key of the whole project (where
    /// the cache is, the lines, the index) or of a whole line (meta) is refused, and a key that does not
    /// exist is refused with the one it most likely meant — a typo would otherwise do nothing, silently.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_setting_must_be_a_known_key_of_one_film()
    {
        foreach (var global in new[] { "paths.cache", "secretsId", "cacheDirectory", "lines", "variants", "meta", "index.search", "project", "requires.fonts", "brand.name", "paths" })
        {
            var error = Assert.Throws<ProjectConfigException>(() => ConfigLayers.ParseSetting(global, "x"));
            Assert.Contains("cannot set it", error.Message, StringComparison.Ordinal);
        }

        var typo = Assert.Throws<ProjectConfigException>(() => ConfigLayers.ParseSetting("look.watermark.opacty", "0.4"));
        Assert.Contains("is not a setting of cueline.json", typo.Message, StringComparison.Ordinal);
        Assert.Contains("Did you mean \"look.watermark.opacity\"?", typo.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the classification of keys is one table that the layers, doctor and the analyzer all read.
    /// Every key of cueline.json has to be covered by a row — a setting added without deciding how far
    /// it reaches would otherwise be allowed everywhere — and no row may name a key that is gone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_key_is_classified_by_one_table_and_every_row_names_a_key()
    {
        var keys = ConfigKeys.All;

        Assert.True(keys.Count > 100, $"Only {keys.Count} keys were found.");
        Assert.All(ConfigKeys.Rules, rule => Assert.Contains(keys, k => k.Path == rule.Prefix));
        Assert.Equal(ConfigKeys.Rules.Count, ConfigKeys.Rules.Select(r => r.Prefix).Distinct(StringComparer.Ordinal).Count());

        // The spec's list of what a variant may change, and of what no story may.
        foreach (var cut in new[] { "look.opening", "look.closing", "look.bumper", "look.outro", "look.watermark", "look.agenda", "look.poster", "look.music", "encoding", "encoding.formats", "paths.film", "paths.films" })
            Assert.True(ConfigKeys.Holds(ConfigKeys.Find(cut)!, k => k.PerVariant), cut);

        foreach (var recorded in new[] { "capture", "url", "look.highlight", "look.click", "look.redact", "look.scroll", "voices", "lexicon", "pronounce", "desktop", "languages" })
            Assert.False(ConfigKeys.Find(recorded)!.PerVariant, recorded);

        foreach (var global in new[] { "paths.cache", "secretsId", "cacheDirectory", "lines", "variants", "meta", "index", "project", "requires", "brand" })
            Assert.False(ConfigKeys.Find(global)!.PerStory, global);

        Assert.Equal(ConfigKeyShape.Raw, ConfigKeys.Find("project")!.Shape);
        Assert.Equal("voices.*.voice", ConfigKeys.Find("Voices.pl.VOICE")!.Path);
    }

    /// <summary>
    /// Why: "project" is the project's own, in any shape, and is passed through exactly as written —
    /// nested objects, lists, numbers — never read or reshaped by Cueline.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_the_project_section_exactly_as_written()
    {
        Write("""{ "project": { "owner": "docs", "tags": ["a", 1, true], "deep": { "x": null } } }""");

        Assert.Equal(
            """{"owner":"docs","tags":["a",1,true],"deep":{"x":null}}""",
            ProjectConfig.Load(root).Project!.ToJsonString());
        Assert.Null(new ProjectConfig().Project);
    }

    /// <summary>
    /// Why: the cut reads a story's settings through the workspace, from what the test wrote into
    /// steps.json — so the command line lays the same line and settings over cueline.json as the test
    /// did, and a variant on top. With nothing to lay, it is the workspace's own settings, untouched.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_workspace_reads_a_storys_settings_from_what_the_test_wrote()
    {
        Write("""
            {
              "paragraphPauseMs": 400,
              "lines": { "admin": { "paragraphPauseMs": 300 } },
              "variants": { "short": { "look": { "poster": { "at": 1 } } } }
            }
            """);

        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var steps = new StepsDocument(
            Json.FormatVersion, "s", 0, 0, false, ["en"], new Dictionary<string, string>(), [],
            Line: "admin", Settings: new Dictionary<string, string?> { ["paragraphPauseMs"] = "250" });

        Assert.Equal(250, workspace.ConfigFor(steps).ParagraphPauseMs);
        Assert.Equal(1, workspace.ConfigFor(steps, "short").Look.Poster!.At);
        Assert.Equal(300, workspace.ConfigFor(steps with { Settings = null }).ParagraphPauseMs);

        var plain = new StepsDocument(Json.FormatVersion, "s", 0, 0, false, ["en"], new Dictionary<string, string>(), []);
        var bare = new Workspace(root, new ProjectConfig(), ProjectPaths.For(root, new ProjectConfig()), null, null);

        Assert.Same(bare.Config, bare.ConfigFor(plain));
    }

    /// <summary>
    /// Why: "files": null in "index.extra" is no list, which the index cannot walk; said when the file is
    /// checked, for the project and for a line, rather than failing later in cueline index.
    /// </summary>
    [Fact]
    public void Files_written_as_null_in_index_extra_is_a_problem()
    {
        var problems = ConfigLayers.Problems(JsonNode.Parse("""
            {
              "index": { "extra": [ { "folder": "docs", "files": null } ] },
              "lines": { "admin": { "index": { "extra": [ { "folder": "docs", "files": null } ] } } }
            }
            """)!.AsObject());

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("\"index.extra\" has \"files\": null", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("\"lines.admin.index.extra\" has \"files\": null", StringComparison.Ordinal));
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);
    }

    public void Dispose() => root.Dispose();
}
