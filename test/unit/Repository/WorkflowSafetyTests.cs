using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>What keeps a release from publishing something unchecked, read off the workflow files.</summary>
public sealed partial class WorkflowSafetyTests
{
    private static readonly string Workflows = Path.Combine(SourceTree.Root, ".github", "workflows");

    private static readonly string Action = Path.Combine(SourceTree.Root, ".github", "actions", "cueline", "action.yml");

    /// <summary>
    /// Why: a tag can be moved to other code, which would then run with what the workflow may do.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_action_of_another_repository_is_pinned_to_a_commit()
    {
        var used = Directory.GetFiles(Workflows, "*.yml").Append(Action)
            .SelectMany(file => Uses().Matches(Read(file)).Select(m => m.Groups["what"].Value))
            .Where(what => !what.StartsWith("./", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(used);
        Assert.All(used, what => Assert.Matches("@[0-9a-f]{40}$", what));
    }

    /// <summary>
    /// Why: a long-lived npm token in the release would publish packages for whoever gets hold of it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_release_publishes_without_a_stored_npm_token()
    {
        var release = Read(Path.Combine(Workflows, "release.yml"));

        Assert.DoesNotContain("NODE_AUTH_TOKEN", release, StringComparison.Ordinal);
        Assert.DoesNotContain("NPM_TOKEN", release, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: without the environment nobody approves a run that can publish under the project's name.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_job_that_can_ask_for_a_publishing_credential_is_gated_by_the_release_environment()
    {
        var gated = 0;

        foreach (var file in Directory.GetFiles(Workflows, "*.yml"))
        {
            var text = Read(file);
            var head = text[..text.IndexOf("\njobs:", StringComparison.Ordinal)];

            Assert.DoesNotContain("id-token: write", head, StringComparison.Ordinal);

            foreach (var (name, job) in Jobs(text).Where(j => j.Value.Contains("id-token: write", StringComparison.Ordinal)))
            {
                Assert.True(Regex.IsMatch(job, "^    environment: release$", RegexOptions.Multiline), $"{name} has no environment: release");
                gated++;
            }
        }

        Assert.NotEqual(0, gated);
    }

    /// <summary>
    /// Why: a package carrying others' code would be published without their licences.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Nothing_is_published_before_the_licences_are_checked()
    {
        var jobs = Jobs(Read(Path.Combine(Workflows, "release.yml")));
        var publishing = jobs.Where(j => j.Key.StartsWith("publish-", StringComparison.Ordinal)).ToList();

        Assert.Contains("check-licences.ps1", jobs["licences"], StringComparison.Ordinal);
        Assert.NotEmpty(publishing);
        Assert.All(publishing, job => Assert.Matches(@"(?m)^    needs: \[[^\]]*\blicences\b[^\]]*\]", job.Value));
    }

    /// <summary>
    /// Why: the action would run a downloaded program that is not the released one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_action_fails_on_a_download_that_does_not_match_its_checksum()
    {
        var action = Read(Action);

        Assert.Contains("--pattern SHA256SUMS", action, StringComparison.Ordinal);
        Assert.Matches(@"if [^\n]*""\$actual"" != ""\$expected""[^\n]*then\n(?:(?!\s*fi\n)[^\n]*\n)*?\s*exit 1\n", action);
    }

    private static string Read(string file) => File.ReadAllText(file).ReplaceLineEndings("\n");

    /// <summary>Each job's name and lines: what is indented under a two-space key after <c>jobs:</c>.</summary>
    private static Dictionary<string, string> Jobs(string workflow)
    {
        var body = workflow[(workflow.IndexOf("\njobs:", StringComparison.Ordinal) + 1)..];
        var starts = JobStart().Matches(body);

        return starts.Select((m, i) => (
                Name: m.Groups["name"].Value,
                Text: body[m.Index..(i + 1 < starts.Count ? starts[i + 1].Index : body.Length)]))
            .ToDictionary(j => j.Name, j => j.Text, StringComparer.Ordinal);
    }

    [GeneratedRegex(@"^\s*(?:-\s+)?uses:\s*[""']?(?<what>[^\s""'#]+)", RegexOptions.Multiline)]
    private static partial Regex Uses();

    [GeneratedRegex(@"^  (?<name>[A-Za-z_][\w-]*):[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex JobStart();
}
