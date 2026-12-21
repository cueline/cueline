using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Doctor
{
    /// <summary>
    /// Where the project keeps each thing, how much the cache holds and how long it is kept — one
    /// line each, ready to print.
    /// </summary>
    public static IReadOnlyList<string> Folders(ProjectPaths paths, CacheEntry? cache)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var retention = (cache ?? new CacheEntry()).RetentionDays;
        var held = CacheRetention.Measure(paths.Cache);

        return
        [
            $"project          {paths.Root}",
            $"films            {paths.Films}{Missing(paths.Films)}",
            $"cache            {paths.Cache}{(Directory.Exists(paths.Cache) ? $"  ({held.Files} file(s), {held.Size}){(paths.CacheIsOwn ? string.Empty : $"  (no {ProjectPaths.CacheTagFileName} — never pruned)")}" : "  (not created yet)")}",
            $"speech           {paths.Speech}{Missing(paths.Speech)}{(paths.SpeechIsOwn ? string.Empty : "  (shared — never pruned)")}",
            $"assets           {paths.Assets}{Missing(paths.Assets)}",
            $"scripts          {paths.Scripts}{Missing(paths.Scripts)}",
            retention == 0
                ? "retention        everything is kept (\"cache.retentionDays\": 0)"
                : $"retention        {retention} day(s) since last use",
        ];
    }

    /// <summary>
    /// A warning for every key in <c>cueline.json</c> that Cueline does not read — one line each,
    /// ready to print.
    /// <para>
    /// A warning, not a fix: the file still works, and nothing is missing from the machine. But a
    /// misspelt key is ignored without a word — <c>"higlight": "outline"</c> leaves every film dimmed
    /// — and this is the one place that can say so before a film is made.
    /// </para>
    /// </summary>
    public static IReadOnlyList<string> UnknownSettings(string json)
        => [.. ConfigSchema.UnknownKeys(json).Select(key =>
            $"setting          WARNING — \"{key}\" in cueline.json is not a setting Cueline reads; a typo? (see {ConfigSchema.Url})")];

    /// <summary>What doctor names as the fix for a problem in the lines or variants of cueline.json.</summary>
    public const string FixConfig = "correct \"lines\" and \"variants\" in cueline.json as said above";

    /// <summary>
    /// Everything wrong with the lines and variants of the project's <c>cueline.json</c> in
    /// <paramref name="root"/> (see <see cref="ConfigLayers.Problems"/>); empty when there is no file
    /// or nothing is wrong.
    /// </summary>
    public static IReadOnlyList<string> ConfigProblems(string root)
    {
        var file = ConfigLayers.Read(Path.Combine(root, ProjectConfig.FileName));

        return file is null ? [] : ConfigLayers.Problems(file);
    }
}
