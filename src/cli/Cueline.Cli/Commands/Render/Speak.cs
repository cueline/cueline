using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Reads a story and says it — the first two things that happen, both before a browser is opened.
/// <para>
/// The order is the point. With the sentences already made and measured, the recording that follows
/// can hold each step on screen until its sentence is over. Done the other way round, the words are
/// fitted to whatever the picture happened to do, and that is a sped-up test with commentary.
/// </para>
/// </summary>
internal static class Speak
{
    /// <inheritdoc cref="Speak"/>
    public static async Task<int> RunAsync(string assemblyPath, string slug)
    {
        var workspace = Workspace.For(assemblyPath);

        Report(await SpeakAsync(workspace, slug));
        Prune(workspace);

        return 0;
    }

    /// <summary>
    /// Throws away what the project's cache has not used for <c>cache.retentionDays</c>, and says
    /// so when there was anything — or why it pruned nothing.
    /// <para>
    /// <b>Only after a command has succeeded.</b> A clip restored from a backup or a build cache
    /// carries the date it was archived; pruned first, it would be deleted moments before the run
    /// that needed it, and paid for again. Used first, it is marked as used and survives.
    /// </para>
    /// </summary>
    internal static void Prune(Workspace workspace)
    {
        var report = CacheRetention.Prune(
            workspace.Paths, workspace.Config.Cache?.RetentionDays ?? CacheEntry.DefaultRetentionDays, DateTime.UtcNow);

        foreach (var warning in report.Warnings)
            Console.Error.WriteLine($"cache      {warning}");

        if (report.Removed.Files > 0)
            Console.WriteLine($"cache      {report.Removed.Files} unused file(s) removed · {report.Removed.Size}");
    }

    /// <summary>
    /// Says a story and leaves the narration beside its other working files — in the voices of the
    /// story's own settings: its line and its <c>[CuelineSetting]</c>s laid over <c>cueline.json</c>,
    /// as the test lays them when it records against the narration's length.
    /// </summary>
    internal static Task<NarrationResult> SpeakAsync(Workspace workspace, string slug)
        => SpeakWithinAsync(workspace, slug, CancellationToken.None);

    /// <summary>
    /// As <see cref="SpeakAsync(Workspace, string)"/>, with the describing run of a story played through
    /// <c>"test.command"</c> ended, with everything it started, when <paramref name="cancel"/> fires (a queue's <c>--timeout</c>).
    /// </summary>
    internal static async Task<NarrationResult> SpeakWithinAsync(Workspace workspace, string slug, CancellationToken cancel)
    {
        var folder = await ReadWithinAsync(workspace, slug, cancel);
        var steps = StepsReader.Read(folder);

        // Only the story's run is ended by the timeout: narration already paid for is kept whole.
        return await new Narrator(workspace.ConfigFor(steps).ForRendering(workspace.Root)).SpeakAsync(steps, folder, CancellationToken.None);
    }

    /// <summary>
    /// Reads the story and writes it down, without saying a word.
    /// <para>
    /// What a silent run does. Useful more often than it sounds: a machine with no speech engine
    /// can still produce the film, the written page and every still picture, and a project that
    /// only wants the written page never needs an engine at all.
    /// </para>
    /// <para>
    /// A .NET story is read out of its assembly, without running anything. A story in any other
    /// language cannot be read from outside, so its own tests are asked to write it down: a describing
    /// run of <c>"test.command"</c> (see <see cref="ContractRunner"/>).
    /// </para>
    /// </summary>
    internal static Task<string> ReadAsync(Workspace workspace, string slug)
        => ReadWithinAsync(workspace, slug, CancellationToken.None);

    /// <summary>
    /// As <see cref="ReadAsync(Workspace, string)"/>, with the describing run of a story played through
    /// <c>"test.command"</c> ended, with everything it started, when <paramref name="cancel"/> fires (a queue's <c>--timeout</c>).
    /// </summary>
    internal static async Task<string> ReadWithinAsync(Workspace workspace, string slug, CancellationToken cancel)
    {
        var folder = workspace.ArtifactsFor(slug);

        if (workspace.IsContract)
        {
            Console.WriteLine($"describing {slug}");

            await ContractRunner.PlayWithinAsync(workspace, slug, null, RunKind.Describe, output: null, cancel);
        }
        else
        {
            StepsFile.Write(workspace.Story(slug).Story, folder);
        }

        return folder;
    }

    /// <summary>
    /// Says what it cost. These two numbers are the reason the cache exists, and printing them is
    /// what makes anyone believe it: a run that says "41 already said" is a run that called a paid
    /// service six times instead of forty-seven.
    /// </summary>
    internal static void Report(NarrationResult result)
    {
        var total = result.Cached + result.Spoken;
        var longest = result.Voice.LongestPerStep.Values.Sum();

        Console.WriteLine(
            $"narration  {total} clips · {result.Cached} already said · {result.Spoken} spoken " +
            $"({result.Characters} characters) · {TimeSpan.FromMilliseconds(longest):mm\\:ss}");

        // What the lexicon or a bracket asked for and the voice could not do. Said, not hidden: the
        // alternative is finding it by listening to the film.
        foreach (var warning in result.Warnings)
            Console.Error.WriteLine($"pronounce  {warning}");
    }
}
