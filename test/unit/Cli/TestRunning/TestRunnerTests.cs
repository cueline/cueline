using System.Reflection;
using System.Reflection.Emit;

using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class TestRunnerTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public TestRunnerTests() => Directory.CreateDirectory(root);

    /// <summary>
    /// Why: every story project that worked before this change runs through VSTest, and it has to
    /// keep running exactly the way it did. This very assembly is such a project (xunit.v3.mtp-off),
    /// so it is the real thing, not a stand-in.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_project_on_vstest_is_still_run_through_dotnet_test()
    {
        Assert.Equal(TestHost.VSTest, TestRunner.Detect(typeof(TestRunnerTests).Assembly.Location));
    }

    /// <summary>
    /// Why: a plain xunit.v3 4.x project is a Microsoft.Testing.Platform application, and the .NET 10
    /// SDK refuses to run it through 'dotnet test &lt;assembly&gt;'. The build marks it, and the marker
    /// together with a reference to xUnit is what sends it down xUnit's own road.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_xunit_application_on_the_testing_platform_is_run_as_a_program()
    {
        var assembly = Emit("XUnitApplication", marker: "true", referencesXunit: true);

        Assert.Equal(TestHost.XUnitApplication, TestRunner.Detect(assembly));
    }

    /// <summary>
    /// Why: MSTest and NUnit can be platform applications too, and they understand the platform's
    /// --filter rather than xUnit's -class. Without xUnit among the references it must not be
    /// mistaken for an xUnit application.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Another_application_on_the_testing_platform_is_run_with_the_platform_filter()
    {
        var assembly = Emit("PlatformApplication", marker: "true", referencesXunit: false);

        Assert.Equal(TestHost.TestingPlatformApplication, TestRunner.Detect(assembly));
    }

    /// <summary>
    /// Why: the marker is a key and a value, and only "true" means the platform built the program.
    /// A reference to xUnit alone proves nothing either — every mtp-off project has one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("false", true)]
    [InlineData(null, true)]
    [InlineData(null, false)]
    public void Without_the_marker_set_to_true_it_is_vstest(string? marker, bool referencesXunit)
    {
        var assembly = Emit($"NoMarker{marker}{referencesXunit}", marker, referencesXunit);

        Assert.Equal(TestHost.VSTest, TestRunner.Detect(assembly));
    }

    /// <summary>
    /// Why: the VSTest command is the one every existing project films with. It must stay word for
    /// word what it was — and start from the project, as it did — or a project that worked yesterday
    /// stops filming today.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_vstest_command_is_the_one_it_always_was()
    {
        var command = Assert.Single(TestRunner.Commands(TestHost.VSTest, Stories, "My.Stories.HowTo", Project));

        Assert.Equal(
            ["test", Stories, "--filter", "FullyQualifiedName~My.Stories.HowTo", "--nologo", "--verbosity", "quiet"],
            command.Arguments);
        Assert.Equal(Project, command.WorkingDirectory);
        Assert.False(command.Buffered);
    }

    /// <summary>
    /// Why: xUnit builds its program with one of two front doors and the assembly does not say which.
    /// The default one (xUnit's own -class) goes first, held back so that a refusal's hundred lines of
    /// help never reach the screen; the other (the platform's --filter-class, with
    /// UseMicrosoftTestingPlatformRunner) is the fallback. Both name the class exactly, so a story
    /// called Alpha never also plays AlphaBeta, and -failSkips stops a skipped story passing with
    /// nothing recorded. Both start in the assembly's folder, where 'dotnet test' would start a test host.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_xunit_application_is_asked_with_its_own_filter_first_and_the_platform_filter_second()
    {
        var commands = TestRunner.Commands(TestHost.XUnitApplication, Stories, "My.Stories.HowTo", Project);

        Assert.Collection(
            commands,
            first =>
            {
                Assert.Equal([Stories, "-class", "My.Stories.HowTo", "-noLogo", "-failSkips"], first.Arguments);
                Assert.True(first.Buffered);
                Assert.Equal(Output, first.WorkingDirectory);
            },
            second =>
            {
                Assert.Equal([Stories, "--filter-class", "My.Stories.HowTo"], second.Arguments);
                Assert.False(second.Buffered);
                Assert.Equal(Output, second.WorkingDirectory);
            });
    }

    /// <summary>
    /// Why: an MSTest or NUnit platform application takes a VSTest-style expression through the
    /// platform's --filter, run as the program itself in its own folder. The trailing dot closes the
    /// class name, so My.Stories.HowTo never also plays My.Stories.HowToo.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Another_platform_application_is_asked_once_with_an_exact_class_filter()
    {
        var command = Assert.Single(TestRunner.Commands(TestHost.TestingPlatformApplication, Stories, "My.Stories.HowTo", Project));

        Assert.Equal([Stories, "--filter", "FullyQualifiedName~My.Stories.HowTo."], command.Arguments);
        Assert.Equal(Output, command.WorkingDirectory);
    }

    /// <summary>
    /// Why: the file that proves a story played is the one the story's own test writes when it stops —
    /// actions.json after measuring, timeline.json after filming, in the language's folder when the
    /// story is filmed per language. Looking anywhere else would prove nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(null, true, "actions.json")]
    [InlineData("pl", true, "actions.json")]
    [InlineData(null, false, "timeline.json")]
    [InlineData("pl", false, "pl/timeline.json")]
    public void The_evidence_of_a_run_is_the_file_the_run_itself_writes(string? language, bool measuring, string expected)
    {
        var evidence = TestRunner.EvidenceFor(root, language, measuring);

        Assert.Equal(Path.Combine(root, expected.Replace('/', Path.DirectorySeparatorChar)), evidence);
    }

    /// <summary>
    /// Why: a test runner whose filter matched nothing finishes with exit code 0 (xUnit prints
    /// Total: 0), and render used to go on and cut the PREVIOUS recording as if it were this one.
    /// Clearing the evidence first and requiring it afterwards turns that into a clear failure.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_run_that_left_nothing_behind_is_a_story_that_did_not_play()
    {
        var evidence = TestRunner.EvidenceFor(root, "en", measuring: false);

        Directory.CreateDirectory(Path.GetDirectoryName(evidence)!);
        File.WriteAllText(evidence, "{}");

        TestRunner.ClearEvidence(evidence);

        var error = Assert.Throws<RenderException>(() => TestRunner.RequireEvidence(evidence, "My.Stories.HowTo"));

        Assert.Contains("did not play", error.Message);
        Assert.Contains("My.Stories.HowTo", error.Message);

        // And a run that did write it goes on.
        File.WriteAllText(evidence, "{}");
        TestRunner.RequireEvidence(evidence, "My.Stories.HowTo");
    }

    /// <summary>
    /// Why: xUnit, NUnit and MSTest run tests in public classes only. An internal story reads and lists
    /// perfectly well, and the test runner then runs nothing and reports success — so it is refused
    /// by name, before anything is played. A public class nested in an internal one is no better.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_class_that_is_not_public_is_refused_by_name()
    {
        StoryAssembly.RequirePublic(typeof(PublicStory));

        var error = Assert.Throws<RenderException>(() => StoryAssembly.RequirePublic(typeof(InternalStory)));
        Assert.Contains(nameof(InternalStory), error.Message);
        Assert.Contains("not public", error.Message);

        Assert.Throws<RenderException>(() => StoryAssembly.RequirePublic(typeof(Hidden.NestedPublicStory)));
    }

    /// <summary>
    /// Why: a desktop story closes the application and then runs what comes after it, and both can
    /// fail. The first failure usually explains the second, so neither may hide the other: one failure
    /// is rethrown as it was, two come out together, closing first.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Two_failures_while_closing_are_both_kept()
    {
        var closing = new InvalidOperationException("closing");
        var after = new TimeoutException("after");
        var ran = false;

        var both = await Assert.ThrowsAsync<AggregateException>(() => Teardown.BothAsync(
            () => throw closing, () => throw after, "both"));
        Assert.Equal([closing, after], both.InnerExceptions);

        var one = await Assert.ThrowsAsync<InvalidOperationException>(() => Teardown.BothAsync(
            () => throw closing, () => { ran = true; return Task.CompletedTask; }, "both"));
        Assert.Same(closing, one);
        Assert.True(ran);

        var second = await Assert.ThrowsAsync<TimeoutException>(() => Teardown.BothAsync(
            () => Task.CompletedTask, () => throw after, "both"));
        Assert.Same(after, second);
    }

    private static string Project => Path.Combine(Path.GetTempPath(), "project");

    private static string Output => Path.Combine(Project, "bin");

    private static string Stories => Path.Combine(Output, "Stories.dll");

    public sealed class PublicStory
    {
    }

    internal sealed class InternalStory
    {
    }

    private static class Hidden
    {
        public sealed class NestedPublicStory
        {
        }
    }

    /// <summary>
    /// Writes a small assembly to disk with or without the marker Microsoft.Testing.Platform puts on
    /// an application it builds, and with or without a reference to xUnit.
    /// </summary>
    private string Emit(string name, string? marker, bool referencesXunit)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(name), typeof(object).Assembly);

        if (marker is not null)
        {
            builder.SetCustomAttribute(new CustomAttributeBuilder(
                typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!,
                [TestRunner.ApplicationMarker, marker]));
        }

        var type = builder.DefineDynamicModule(name).DefineType("Story", TypeAttributes.Public | TypeAttributes.Class);

        if (referencesXunit)
        {
            // A parameter of an xUnit type is enough to make the assembly reference xUnit.
            var method = type.DefineMethod("Plays", MethodAttributes.Public | MethodAttributes.Static, typeof(void), [typeof(FactAttribute)]);

            method.GetILGenerator().Emit(OpCodes.Ret);
        }

        type.CreateType();

        var path = Path.Combine(root, $"{name}.dll");

        builder.Save(path);

        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }
}
