using Cueline.Artifacts;
using Cueline.Cli;

namespace Cueline.Tests;

public sealed class ContractRunnerTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cueline-project");

    private static readonly string Work = Path.Combine(Root, ".cueline", "cache", "work", "a-story");

    /// <summary>
    /// Why: a test in another language learns what to do from one flag and where to write from the
    /// folders, and from nothing else. Each kind of run sets exactly its own flag, the story, the
    /// project and both folders — absolute — and CUELINE_OUT is the language's folder when one language
    /// is filmed, so the timeline lands where the cut reads it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(RunKind.Describe, ContractEnvironment.Describe)]
    [InlineData(RunKind.Measure, ContractEnvironment.Measure)]
    [InlineData(RunKind.Record, ContractEnvironment.Record)]
    [InlineData(RunKind.Frames, ContractEnvironment.Frames)]
    public void Each_run_is_told_its_kind_its_story_and_its_folders(RunKind kind, string flag)
    {
        var variables = ContractRunner.Environment(Root, Work, "a-story", "pl", kind);

        Assert.Equal("1", variables[flag]);
        Assert.Equal("a-story", variables[ContractEnvironment.Story]);
        Assert.Equal("pl", variables[ContractEnvironment.Language]);
        Assert.Equal(Path.GetFullPath(Root), variables[ContractEnvironment.Project]);
        Assert.Equal(Path.GetFullPath(Work), variables[ContractEnvironment.Work]);
        Assert.Equal(Path.GetFullPath(Path.Combine(Work, "pl")), variables[ContractEnvironment.Out]);

        // One kind of run, never two.
        var flags = new[] { ContractEnvironment.Describe, ContractEnvironment.Measure, ContractEnvironment.Record, ContractEnvironment.Frames, ContractEnvironment.List };
        Assert.Single(flags, variables.ContainsKey);
    }

    /// <summary>
    /// Why: one recording serves every language unless the story is filmed per language — then there is
    /// no CUELINE_LANG, and the run's own folder is the story's. A listing run has no story at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_run_for_every_language_has_no_language_and_a_listing_run_no_story()
    {
        var once = ContractRunner.Environment(Root, Work, "a-story", null, RunKind.Record);

        Assert.False(once.ContainsKey(ContractEnvironment.Language));
        Assert.Equal(once[ContractEnvironment.Work], once[ContractEnvironment.Out]);

        var listing = ContractRunner.Environment(Root, Work, null, null, null);

        Assert.Equal("1", listing[ContractEnvironment.List]);
        Assert.False(listing.ContainsKey(ContractEnvironment.Story));
    }

    /// <summary>
    /// Why: most test runners filter on their command line, so {story} and {lang} are filled in there —
    /// and a language left out is an empty string, never the literal placeholder a runner would search for.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_command_line_names_the_story_and_the_language()
    {
        Assert.Equal("pytest -k a-story --lang=pl", ContractRunner.Expand("pytest -k {story} --lang={lang}", "a-story", "pl"));
        Assert.Equal("pytest -k a-story --lang=", ContractRunner.Expand("pytest -k {story} --lang={lang}", "a-story", null));
    }

    /// <summary>
    /// Why: "test.env" is the project's, and the CUELINE_* variables are Cueline's. A project's env that
    /// happens to name a CUELINE_ folder must not send a run's files somewhere the cut never looks, so
    /// Cueline's own are set last. "test.cwd" is relative to the project, wherever render was started.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cuelines_own_variables_win_and_the_command_starts_where_the_project_says()
    {
        var test = new TestEntry
        {
            Command = "npm test -- {story}",
            Cwd = "web",
            Env = new() { ["BASE_URL"] = "http://localhost:3000", [ContractEnvironment.Out] = "/somewhere/else" },
        };
        var variables = ContractRunner.Environment(Root, Work, "a-story", null, RunKind.Record);

        var start = ContractRunner.StartInfo(test, Root, variables, "a-story", null);

        Assert.Equal("http://localhost:3000", start.Environment["BASE_URL"]);
        Assert.Equal(variables[ContractEnvironment.Out], start.Environment[ContractEnvironment.Out]);
        Assert.Equal(Path.GetFullPath(Path.Combine(Root, "web")), start.WorkingDirectory);

        // Through the shell, as typed at a prompt: cmd /d /s /c "<line>" strips exactly the outer quotes.
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal("cmd.exe", start.FileName);
            Assert.Equal("/d /s /c \"npm test -- a-story\"", start.Arguments);
        }
        else
        {
            Assert.Equal("/bin/sh", start.FileName);
            Assert.Equal(["-c", "npm test -- a-story"], start.ArgumentList);
        }
    }

    /// <summary>
    /// Why: a run is told exactly one kind and at most one language. A CUELINE_ variable left in the
    /// shell cueline was started from, or set by "test.env", would reach the test beside this run's —
    /// a stale CUELINE_LANG on a run for every language, a second flag on a measuring run. Every
    /// contract variable is taken out before this run's own are put in.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void No_contract_variable_from_elsewhere_reaches_the_run()
    {
        var environment = new Dictionary<string, string?>
        {
            [ContractEnvironment.Language] = "de",
            [ContractEnvironment.Record] = "1",
            ["PATH"] = "/usr/bin",
        };

        ContractRunner.Apply(environment, ContractRunner.Environment(Root, Work, "a-story", null, RunKind.Measure));

        Assert.False(environment.ContainsKey(ContractEnvironment.Language));
        Assert.False(environment.ContainsKey(ContractEnvironment.Record));
        Assert.Equal("1", environment[ContractEnvironment.Measure]);
        Assert.Equal("/usr/bin", environment["PATH"]);
    }

    /// <summary>
    /// Why: `cueline render my-story` is a story played through test.command and `cueline render
    /// bin/Stories.dll my-story` is a .NET one. The two forms are told apart by the first argument
    /// alone, so a slug must never be taken for an assembly, nor an assembly for a slug.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_assembly_is_told_apart_from_a_slug()
    {
        Assert.True(Arguments.IsAssembly("bin/Release/net10.0/Stories.dll"));
        Assert.True(Arguments.IsAssembly("Stories.EXE"));
        Assert.False(Arguments.IsAssembly("looking-up-a-destination"));
        Assert.False(Arguments.IsAssembly("a-film-without-dotnet"));
    }
    /// <summary>
    /// Why: a test run that prints a private key would put its lines on the console and into CI logs.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_private_key_in_a_test_runs_output_is_one_marker()
    {
        const string Body = "MIIEowIBAAKCAQEAfakeKeyBodyLine";
        var output = $"ok\n-----BEGIN {"RSA"} PRIVATE KEY-----\n{Body}\n{Body}\n-----END {"RSA"} PRIVATE KEY-----\ndone\n";
        using var from = new StreamReader(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(output)));
        var to = new StringWriter { NewLine = "\n" };

        await ContractRunner.CopyAsync(from, to);

        Assert.Equal($"ok\n{Cueline.Render.Scan.SecretDetectors.Hidden}\ndone\n", to.ToString());
    }
}
