using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// Works out how to play one story of a built test assembly, without asking the project anything.
/// <para>
/// Not always <c>dotnet test &lt;assembly&gt; --filter …</c>: that is VSTest, and the .NET 10 SDK refuses
/// to run a Microsoft.Testing.Platform application that way — which is what every new xUnit v3 project is. Such an application is a program: run it
/// directly and it plays its own tests, with whatever environment it is given, and no global.json
/// or SDK mode has to agree first.
/// </para>
/// <para>
/// Which one an assembly is, the build wrote down: an application built on the platform carries
/// <c>[assembly: AssemblyMetadata("Microsoft.Testing.Platform.Application", "true")]</c>. Read with
/// System.Reflection.Metadata, so nothing is loaded and nothing runs.
/// </para>
/// </summary>
internal static class TestRunner
{
    /// <summary>The assembly metadata key Microsoft.Testing.Platform writes into an application it builds.</summary>
    public const string ApplicationMarker = "Microsoft.Testing.Platform.Application";

    /// <summary>
    /// The exit code with which Microsoft.Testing.Platform refuses a command line it does not
    /// understand. A refusal runs no test, so the next way of asking is safe to try.
    /// </summary>
    public const int RefusedCommandLine = 5;

    /// <summary>The exit code with which Microsoft.Testing.Platform says the filter matched no test.</summary>
    public const int ZeroTestsRan = 8;

    /// <summary>How this assembly wants to be run.</summary>
    public static TestHost Detect(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);

        if (!pe.HasMetadata)
            return TestHost.VSTest;

        var reader = pe.GetMetadataReader();

        if (!IsTestingPlatformApplication(reader))
            return TestHost.VSTest;

        return References(reader, name => name.StartsWith("xunit.v3", StringComparison.OrdinalIgnoreCase))
            ? TestHost.XUnitApplication
            : TestHost.TestingPlatformApplication;
    }

    /// <summary>
    /// The commands that play one story, in the order to try them.
    /// <para>
    /// Two for an xUnit application, because xUnit builds it with one of two front doors and the
    /// assembly does not say which. By default it answers to xUnit's own command line
    /// (<c>-class</c>) and keeps the platform's for <c>dotnet test</c>; with
    /// <c>UseMicrosoftTestingPlatformRunner</c> it answers to the platform's (<c>--filter-class</c>).
    /// The first is tried first; a refusal (<see cref="RefusedCommandLine"/>) runs nothing and moves
    /// to the second. Its output is therefore held back (<see cref="TestCommand.Buffered"/>) and shown
    /// only when it was not a refusal — a refusal prints the platform's whole help.
    /// </para>
    /// <para>
    /// The new filters name the story's class exactly; <c>-failSkips</c> makes a skipped story a
    /// failure rather than a pass with nothing recorded. VSTest keeps the command it always had.
    /// </para>
    /// <para>
    /// A test application is started in its own output folder, where <c>dotnet test</c> would start
    /// its test host; VSTest is started from the project, as before.
    /// </para>
    /// </summary>
    public static IReadOnlyList<TestCommand> Commands(TestHost host, string assemblyPath, string storyType, string projectRoot)
    {
        var output = Path.GetDirectoryName(Path.GetFullPath(assemblyPath))!;

        return host switch
        {
            TestHost.XUnitApplication =>
            [
                new([assemblyPath, "-class", storyType, "-noLogo", "-failSkips"], output, Buffered: true),
                new([assemblyPath, "--filter-class", storyType], output, Buffered: false),
            ],
            TestHost.TestingPlatformApplication =>
            [
                // The trailing dot ends the class name: My.Story. matches My.Story.Plays, never My.StoryTwo.
                new([assemblyPath, "--filter", $"FullyQualifiedName~{storyType}."], output, Buffered: false),
            ],
            _ =>
            [
                new(["test", assemblyPath, "--filter", $"FullyQualifiedName~{storyType}", "--nologo", "--verbosity", "quiet"], projectRoot, Buffered: false),
            ],
        };
    }

    /// <summary>
    /// The file a played story leaves behind: <c>actions.json</c> after a measuring run,
    /// <c>timeline.json</c> after a filmed one — in the language's own folder when the story is
    /// filmed per language. Written by the story's test once it has stopped, and by nothing else.
    /// </summary>
    /// <param name="artifacts">The story's working folder.</param>
    /// <param name="language">The language being filmed, or <c>null</c> when the story is filmed once.</param>
    /// <param name="measuring">Whether this is the measuring run.</param>
    public static string EvidenceFor(string artifacts, string? language, bool measuring)
        => EvidenceFor(artifacts, language, measuring ? RunKind.Measure : RunKind.Record);

    /// <summary>
    /// The file a played story leaves behind, for any kind of run — <c>stills.json</c> after a
    /// frames-only one, in the language's own folder like a timeline.
    /// </summary>
    /// <param name="artifacts">The story's working folder.</param>
    /// <param name="language">The language being filmed, or <c>null</c> when the story is filmed once.</param>
    /// <param name="kind">What the run was for.</param>
    public static string EvidenceFor(string artifacts, string? language, RunKind kind)
    {
        if (kind == RunKind.Measure)
            return Path.Combine(artifacts, ActionsFile.FileName);

        if (kind == RunKind.Describe)
            return Path.Combine(artifacts, StepsFile.FileName);

        var folder = language is null ? artifacts : Path.Combine(artifacts, language);

        return Path.Combine(folder, kind == RunKind.Frames ? StillsFile.FileName : TimelineFile.FileName);
    }

    /// <summary>
    /// Removes what an earlier run of the story left, so that only this run can put it back.
    /// </summary>
    public static void ClearEvidence(string evidence)
    {
        if (File.Exists(evidence))
            File.Delete(evidence);
    }

    /// <summary>
    /// Refuses to go on when the test runner succeeded but the story did not play.
    /// <para>
    /// A filter that matches nothing is not a failure to a test runner: xUnit says <c>Total: 0</c>,
    /// VSTest warns, and both finish with exit code 0. Cutting after that would cut the
    /// <b>previous</b> recording and call it this one.
    /// </para>
    /// </summary>
    public static void RequireEvidence(string evidence, string storyType)
    {
        if (!File.Exists(evidence))
            throw new RenderException(
                $"The story did not play: the test runner finished without error, but '{storyType}' left no " +
                $"{Path.GetFileName(evidence)}, so no test of it ran. Check that the class is public and that " +
                "the test framework can find it — an NUnit story needs [TestFixture], an MSTest one [TestClass]. " +
                "Nothing was cut.");
    }

    private static bool IsTestingPlatformApplication(MetadataReader reader)
    {
        foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);

            if (!Is(reader, attribute, "System.Reflection", "AssemblyMetadataAttribute"))
                continue;

            var value = reader.GetBlobReader(attribute.Value);

            // Prolog, then the two string arguments of AssemblyMetadataAttribute(key, value).
            if (value.ReadUInt16() != 1)
                continue;

            if (value.ReadSerializedString() == ApplicationMarker &&
                string.Equals(value.ReadSerializedString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Is(MetadataReader reader, CustomAttribute attribute, string ns, string name)
    {
        if (attribute.Constructor.Kind != HandleKind.MemberReference)
            return false;

        var parent = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;

        if (parent.Kind != HandleKind.TypeReference)
            return false;

        var type = reader.GetTypeReference((TypeReferenceHandle)parent);

        return reader.StringComparer.Equals(type.Namespace, ns) && reader.StringComparer.Equals(type.Name, name);
    }

    private static bool References(MetadataReader reader, Func<string, bool> name)
        => reader.AssemblyReferences.Any(r => name(reader.GetString(reader.GetAssemblyReference(r).Name)));
}
