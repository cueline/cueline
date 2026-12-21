using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli.Mcp;

using ModelContextProtocol;

namespace Cueline.Tests;

/// <summary>
/// cueline mcp --beginner: a person who does not program starts the server where they are, and the
/// agent makes the project, dresses the film, connects a voice and opens the film for them.
/// </summary>
public sealed class BeginnerToolsTests : IDisposable
{
    private static readonly string[] BeginnerOnly = ["connect_voice", "create_project", "open_film", "setup_film", "shared_lexicon"];

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-beginner-" + Guid.NewGuid().ToString("N"));

    public BeginnerToolsTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// Why: the person has no project and does not know what one is. The server has to start where
    /// they are, offer the tools that make one, and tell the agent to make it when a tool needs it.
    /// </summary>
    [Fact]
    public async Task Starts_without_a_project_and_says_to_make_one()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder));

        var tools = (await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(t => t.Name).ToList();
        var listed = await mcp.CallAsync("list_stories", []);

        Assert.All(BeginnerOnly, name => Assert.Contains(name, tools));
        Assert.Contains("render", tools);
        Assert.True(listed.IsError);
        Assert.Contains("create_project", McpHarness.Text(listed), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a developer's server stays as it was, writing nothing; only --beginner adds the tools that
    /// write files.
    /// </summary>
    [Fact]
    public async Task A_developers_server_has_none_of_the_beginner_tools()
    {
        File.WriteAllText(Path.Combine(folder, "cueline.json"), """{ "languages": ["en"] }""");

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(folder));

        var tools = (await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(t => t.Name);

        Assert.Empty(tools.Intersect(BeginnerOnly));
    }

    /// <summary>
    /// Why: the project is made in a folder of its own below where the person is, never above it or
    /// elsewhere, and only once.
    /// </summary>
    [Fact]
    public async Task Makes_the_project_below_the_folder_once()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder));

        var outside = await mcp.CallAsync("create_project", new() { ["folder"] = "../elsewhere" });
        var made = await mcp.CallAsync("create_project", new() { ["languages"] = "pl, en" });
        var again = await mcp.CallAsync("create_project", []);

        Assert.True(outside.IsError);
        Assert.False(made.IsError ?? false, McpHarness.Text(made));
        Assert.True(File.Exists(Path.Combine(folder, BeginnerTools.DefaultFolder, "cueline.json")));
        Assert.Equal("pl", McpHarness.Json(made).GetProperty("languages")[0].GetString());
        Assert.True(again.IsError);
        Assert.Contains("already", McpHarness.Text(again), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the next conversation starts in the same folder as the first; the project made below it
    /// is found again, and nothing is made twice.
    /// </summary>
    [Fact]
    public async Task Finds_the_project_it_made_when_started_again()
    {
        await using (var first = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder)))
            await first.CallAsync("create_project", []);

        await using var again = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder));
        var made = await again.CallAsync("create_project", []);

        Assert.True(made.IsError);
        Assert.Contains(BeginnerTools.DefaultFolder, McpHarness.Text(made), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: setup_film changes only what the person chose; the comments cueline init wrote, which
    /// explain the file, stay. A wrong colour is refused and the file is left as it was.
    /// </summary>
    [Fact]
    public async Task Sets_the_look_and_keeps_the_comments()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder));
        await mcp.CallAsync("create_project", []);

        var file = Path.Combine(folder, BeginnerTools.DefaultFolder, "cueline.json");
        var before = File.ReadAllText(file);

        var wrong = await mcp.CallAsync("setup_film", new() { ["accent"] = "blue" });
        Assert.True(wrong.IsError);
        Assert.Equal(before, File.ReadAllText(file));

        var set = await mcp.CallAsync("setup_film", new() { ["name"] = "Mapa", ["accent"] = "#0a66ff", ["highlight"] = "outline" });
        var after = File.ReadAllText(file);
        var config = ConfigEdit.Get(after, "brand")!;

        Assert.False(set.IsError ?? false, McpHarness.Text(set));
        Assert.Contains("// Every language this project ships.", after, StringComparison.Ordinal);
        Assert.Equal("#0a66ff", config["colors"]!["accent"]!.GetValue<string>());
        Assert.Equal("Mapa", config["name"]!.GetValue<string>());
        Assert.Equal("outline", ConfigEdit.Get(after, "look")!["highlight"]!.GetValue<string>());
    }

    /// <summary>Why: a key is put in place of the old value, or added after the last one, around comments and a trailing comma.</summary>
    [Fact]
    public void Edits_one_key_and_leaves_the_rest_of_the_text()
    {
        const string text = """
            {
              // the languages
              "languages": ["en"],
              "look": { "highlight": "dim" }, // trailing
            }
            """;

        var replaced = ConfigEdit.Set(text, "languages", new JsonArray("pl"));
        var added = ConfigEdit.Merge(replaced, "brand", new JsonObject { ["name"] = "Łódź" });
        var merged = ConfigEdit.Merge(added, "look", new JsonObject { ["scroll"] = "center" });

        Assert.Contains("// the languages", merged, StringComparison.Ordinal);
        Assert.Contains("// trailing", merged, StringComparison.Ordinal);
        Assert.Equal("pl", ConfigEdit.Get(merged, "languages")![0]!.GetValue<string>());
        Assert.Equal("Łódź", ConfigEdit.Get(merged, "brand")!["name"]!.GetValue<string>());
        Assert.Equal("dim", ConfigEdit.Get(merged, "look")!["highlight"]!.GetValue<string>());
        Assert.Equal("center", ConfigEdit.Get(merged, "look")!["scroll"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: the key goes from the person's window into the key store and nowhere else: the agent learns
    /// which settings were saved, never what they say, and a page under another path gets nothing.
    /// </summary>
    [Fact]
    public async Task Saves_the_key_from_the_window_and_never_returns_it()
    {
        const string key = "secret-key-123";
        var store = Path.Combine(folder, "store", "secrets.json");
        Task? person = null;

        var tools = new BeginnerTools(new ProjectHolder(folder, null), Cueline.Cli.Mcp.ChildLauncher.Cueline(), address => person = Fill(address))
        {
            Store = store,
        };

        var connected = await tools.ConnectVoiceAsync("azure", 30, TestContext.Current.CancellationToken);
        await person!;

        var saved = JsonNode.Parse(File.ReadAllText(store))!;

        Assert.Equal(["CUELINE_AZURE_SPEECH_KEY", "CUELINE_AZURE_SPEECH_REGION"], connected.Saved.Order(StringComparer.Ordinal));
        Assert.Equal(key, saved["CUELINE_AZURE_SPEECH_KEY"]!.GetValue<string>());
        Assert.Equal("westeurope", saved["CUELINE_AZURE_SPEECH_REGION"]!.GetValue<string>());
        Assert.DoesNotContain(key, System.Text.Json.JsonSerializer.Serialize(connected), StringComparison.Ordinal);

        static async Task Fill(string address)
        {
            using var http = new HttpClient();
            var elsewhere = await http.GetAsync(new Uri(new Uri(address), "/not-the-token/"));
            var page = await http.GetStringAsync(new Uri(address));

            Assert.Equal(System.Net.HttpStatusCode.NotFound, elsewhere.StatusCode);
            Assert.Contains("KEY 1", page, StringComparison.Ordinal);

            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["CUELINE_AZURE_SPEECH_KEY"] = key,
                ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope",
            });

            (await http.PostAsync(new Uri(address), form)).EnsureSuccessStatusCode();
        }
    }

    /// <summary>
    /// Why: the film ends the conversation in front of the person, not as a path they have to find —
    /// and the player gets a copy, so the film it shows is never locked against the next render.
    /// </summary>
    [Fact]
    public void Opens_the_newest_film()
    {
        File.WriteAllText(Path.Combine(folder, "cueline.json"), """{ "languages": ["pl"], "paths": { "films": "films" } }""");
        var older = Path.Combine(folder, "films", "walk", "pl", "walk-pl.mp4");
        var newer = Path.Combine(folder, "films", "map", "pl", "map-pl.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(older)!);
        Directory.CreateDirectory(Path.GetDirectoryName(newer)!);
        File.WriteAllText(older, "x");
        File.WriteAllText(newer, "x");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-1));

        string? opened = null;
        var tools = new BeginnerTools(new ProjectHolder(folder, McpProject.Open(folder, null)), Cueline.Cli.Mcp.ChildLauncher.Cueline(), a => opened = a);

        Assert.Equal(newer, tools.OpenFilm().Film);
        Assert.NotEqual(newer, opened);
        Assert.StartsWith(Path.Combine(folder, ".cueline", "cache", "viewing"), opened, StringComparison.Ordinal);
        Assert.True(File.Exists(opened));
        Assert.Equal(older, tools.OpenFilm("walk", "pl", show: false).Film);
        Assert.Throws<McpException>(() => tools.OpenFilm("nothing"));
    }

    /// <summary>
    /// Why: the words of a person's trade belong in one file every project reads, not copied into each
    /// cueline.json. The first call makes the file and lists it; a second changes nothing, and the
    /// comments cueline.json explains itself with stay.
    /// </summary>
    [Fact]
    public void Makes_the_shared_lexicon_and_links_it_once()
    {
        var (tools, config) = Project();
        var shared = Path.Combine(folder, "home", ".cueline", "lexicon.json");

        var first = tools.SharedLexicon(shared);
        var made = File.ReadAllText(shared);
        var again = tools.SharedLexicon(shared);
        var listed = ConfigEdit.Get(File.ReadAllText(config), "lexiconFiles")!.AsArray();

        Assert.True(first.Created);
        Assert.True(first.Linked);
        Assert.Equal(shared, first.File);
        Assert.NotNull(JsonNode.Parse(made)!["pl"]);
        Assert.False(again.Created);
        Assert.False(again.Linked);
        Assert.Equal(made, File.ReadAllText(shared));
        Assert.Equal([shared], listed.Select(l => l!.GetValue<string>()));
        Assert.Contains("// the films' languages", File.ReadAllText(config), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a shared lexicon the person already keeps holds words other projects rely on. It is only
    /// listed, never rewritten, and the project reads its words from then on.
    /// </summary>
    [Fact]
    public void Links_an_existing_lexicon_without_changing_it()
    {
        var (tools, _) = Project();
        var shared = Path.Combine(folder, "words.json");
        const string words = """{ "pl": { "Zorbic": "Zorbik" } }""";
        File.WriteAllText(shared, words);

        var linked = tools.SharedLexicon("words.json");
        var lexicon = LexiconFiles.Merge(ProjectConfig.Load(folder), folder);

        Assert.False(linked.Created);
        Assert.True(linked.Linked);
        Assert.Equal(words, File.ReadAllText(shared));
        Assert.Equal("Zorbik", lexicon["pl"]["Zorbic"].Say);
    }

    /// <summary>
    /// Why: a file cueline.json already lists is not listed again because the agent names it another
    /// way — relative there, in full here — or two layers of the same words would merge with themselves.
    /// </summary>
    [Fact]
    public void Knows_a_listed_lexicon_by_another_spelling_of_its_path()
    {
        var (tools, config) = Project();
        File.WriteAllText(Path.Combine(folder, "words.json"), """{ "pl": { "Zorbic": "Zorbik" } }""");
        tools.SharedLexicon("words.json");

        var again = tools.SharedLexicon(Path.Combine(folder, "words.json"));

        Assert.False(again.Linked);
        Assert.Equal(["words.json"], ConfigEdit.Get(File.ReadAllText(config), "lexiconFiles")!.AsArray().Select(l => l!.GetValue<string>()));
    }

    /// <summary>
    /// Why: only a lexicon is linked. A file that is not .json is refused, and one that is not a
    /// lexicon leaves cueline.json as it was, so the project keeps rendering.
    /// </summary>
    [Fact]
    public void Refuses_what_is_not_a_lexicon_and_keeps_cueline_json()
    {
        var (tools, config) = Project();
        var before = File.ReadAllText(config);
        File.WriteAllText(Path.Combine(folder, "broken.json"), "[1, 2]");

        Assert.Throws<McpException>(() => tools.SharedLexicon("notes.txt"));
        Assert.Throws<McpException>(() => tools.SharedLexicon("broken.json"));
        Assert.Equal(before, File.ReadAllText(config));
    }

    /// <summary>
    /// Why: the agent has to know what the shared lexicon is and that it asks first; the tool's own
    /// description is what it reads. With no file named, it lives in the person's profile.
    /// </summary>
    [Fact]
    public async Task Says_what_the_shared_lexicon_is_and_to_ask_first()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder));

        var tool = (await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Single(t => t.Name == "shared_lexicon");

        Assert.Contains("lexiconFiles", tool.Description, StringComparison.Ordinal);
        Assert.Contains("only after a yes", tool.Description, StringComparison.Ordinal);
        Assert.Contains("shared_lexicon", HouseRules.Beginner, StringComparison.Ordinal);
        Assert.Equal("~/.cueline/lexicon.json", BeginnerTools.DefaultSharedLexicon);
    }

    private (BeginnerTools Tools, string Config) Project()
    {
        var config = Path.Combine(folder, "cueline.json");
        File.WriteAllText(config, """
            {
              // the films' languages
              "languages": ["pl"]
            }
            """);

        return (new BeginnerTools(new ProjectHolder(folder, McpProject.Open(folder, null)), Cueline.Cli.Mcp.ChildLauncher.Cueline(), _ => { }), config);
    }
}
