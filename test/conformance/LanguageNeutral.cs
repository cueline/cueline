using System.Diagnostics;
using System.Text;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

using Xunit;

namespace Cueline.Conformance;

/// <summary>
/// The frozen cases, played back through the path of <c>cueline render</c> that knows no .NET: a test
/// command in another language (<c>fixtures/replay.py</c>), the <c>CUELINE_*</c> variables, and only
/// the files it wrote.
/// <para>
/// What has to come out is what the .NET path cut, byte for byte: the same plan, the same subtitles and
/// the same written page. The story side (<c>steps.json</c>) and the renderer side are both
/// deterministic, so both are compared exactly; the timeline is measured in a real browser and is
/// input here, as it is everywhere in this suite.
/// </para>
/// </summary>
[Trait("Category", "Conformance")]
public sealed class LanguageNeutral : IDisposable
{
    private readonly string project = Directory.CreateTempSubdirectory("cueline-neutral-").FullName;

    /// <summary>The frozen cases, one test each.</summary>
    public static TheoryData<string> Cases() => [.. Case.Frozen()];

    /// <summary>
    /// Why: a project in any language is promised the same film as a .NET one from the same files. This
    /// plays every frozen case through "test.command" — describe, then record each language — and
    /// requires the steps the command wrote to be the case's own bytes, and the cut of what it wrote to
    /// be the .NET path's expected plan, subtitles and guide, byte for byte. The fixture fails on any
    /// variable missing or wrong, so the environment is checked on every run as well.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_frozen_case_played_through_a_test_command_cuts_into_the_same_film(string name)
    {
        var frozen = Path.Combine(Sandbox.Cases, name);
        var steps = Json.Read<StepsDocument>(Path.Combine(frozen, StepsFile.FileName));

        WriteProject(frozen, steps);

        var workspace = Workspace.ForProject(project);

        // Describe: the command writes steps.json, exactly as the case froze it.
        var work = await Speak.ReadAsync(workspace, steps.Slug);

        Assert.Equal(
            File.ReadAllBytes(Path.Combine(frozen, StepsFile.FileName)),
            File.ReadAllBytes(Path.Combine(work, StepsFile.FileName)));

        // Record: once per language when the story is filmed per language, once otherwise.
        IReadOnlyList<string?> runs = steps.PerLanguage ? [.. steps.Languages] : [null];

        foreach (var language in runs)
            await ContractRunner.PlayAsync(workspace, steps.Slug, language, RunKind.Record);

        // What the narrator and the run settings would have left beside it.
        File.Copy(Path.Combine(frozen, VoiceFile.FileName), Path.Combine(work, VoiceFile.FileName), overwrite: true);
        File.Copy(Path.Combine(frozen, RenderInputs.FileName), Path.Combine(work, RenderInputs.FileName), overwrite: true);

        Assert.Multiple([.. Case.Cut(work).Select(made => (Action)(() =>
        {
            var expected = File.ReadAllText(Path.Combine(frozen, made.Key));

            Assert.True(
                expected == made.Value,
                $"{name}/{made.Key.Replace('\\', '/')}: the language-neutral path cut something other than the .NET path.");
        }))]);
    }

    /// <summary>
    /// Why: a run whose command wrote nothing must never be cut — the previous recording would be cut
    /// and called this one. A test command that exits 0 and plays no story is exactly what a filter
    /// matching nothing looks like, so render has to refuse it and name the file that is missing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_test_command_that_plays_nothing_is_refused()
    {
        File.WriteAllText(Path.Combine(project, ProjectConfig.FileName), $$"""
            { "languages": ["en"], "test": { "command": "{{Python.Command}} -c \"pass\"" } }
            """);

        var workspace = Workspace.ForProject(project);
        var refused = await Assert.ThrowsAsync<Render.RenderException>(() => Speak.ReadAsync(workspace, "nothing-here"));

        Assert.Contains(StepsFile.FileName, refused.Message, StringComparison.Ordinal);
        Assert.Contains("Nothing was cut", refused.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(project, recursive: true);
        }
        catch (IOException)
        {
            // A file still held on a slow machine; the folder is in the system's temporary space.
        }
    }

    private void WriteProject(string frozen, StepsDocument steps)
    {
        var languages = string.Join(", ", steps.Languages.Select(l => $"\"{l}\""));
        var script = Path.Combine(Sandbox.Root, "fixtures", "replay.py");

        File.WriteAllText(
            Path.Combine(project, ProjectConfig.FileName),
            $$"""
            {
              "languages": [{{languages}}],
              "test": {
                "command": "{{Python.Command}} -I \"{{Escape(script)}}\"",
                "env": { "FIXTURE_CASE": "{{Escape(frozen)}}" }
              }
            }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string Escape(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    /// <summary>The Python 3 on this machine: <c>python3</c>, or <c>python</c> where that is its name (Windows).</summary>
    private static class Python
    {
        public static string Command { get; } = Find();

        private static string Find()
        {
            foreach (var name in new[] { "python3", "python" })
            {
                try
                {
                    using var process = Process.Start(new ProcessStartInfo(name, "--version")
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                    });

                    if (process is null)
                        continue;

                    var said = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();

                    process.WaitForExit();

                    if (process.ExitCode == 0 && said.StartsWith("Python 3", StringComparison.Ordinal))
                        return name;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Not on this machine under that name.
                }
            }

            throw new InvalidOperationException(
                "The language-neutral conformance cases need Python 3 on the PATH (python3, or python on Windows): " +
                "their test command is a Python script, standing for a project with no .NET in it.");
        }
    }
}
