using System.Globalization;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Gives a film that already exists its cover, the way <c>look.poster</c> does at the end of a cut.
/// <para>
/// Here for films made before a project asked for one, and for the odd film whose frame differs from
/// the project's: nobody should have to record anything again for the sake of a thumbnail.
/// </para>
/// </summary>
internal static class Poster
{
    /// <inheritdoc cref="Poster"/>
    public static async Task<int> RunAsync(string film, string? at)
    {
        var picture = await new Cover().MakeAsync(film, Moment(film, at));

        Console.WriteLine($"poster  {picture}");

        if (Record(film, picture) && ProjectRoot.Find(Path.GetDirectoryName(Path.GetFullPath(film))!) is { } root)
            FilmIndex.AfterFilms(root, Console.Out);

        return 0;
    }

    /// <summary>
    /// Writes the new cover into the manifest beside the film, when there is one, so that the index —
    /// made from manifests, never from the folder — shows it: a cover the page never shows was the very
    /// thumbnail this command is for. Returns whether a manifest was changed.
    /// </summary>
    /// <param name="film">The film.</param>
    /// <param name="picture">Its cover, just made.</param>
    internal static bool Record(string film, string picture)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(film))!;
        var path = Path.Combine(folder, FilmManifest.FileFor(Path.GetFileNameWithoutExtension(film)));

        if (!File.Exists(path) || FilmManifest.TryRead(path) is not { } manifest)
            return false;

        var poster = Path.GetFileName(picture);

        if (manifest.Poster == poster)
            return false;

        Json.Write(manifest with { Poster = poster }, folder, Path.GetFileName(path));

        return true;
    }

    /// <summary>
    /// The moment to take: what was typed, or else what the project says.
    /// <para>
    /// The project is looked for from the film and then from the working directory, because a
    /// published film usually sits outside the project that made it.
    /// </para>
    /// </summary>
    public static double Moment(string film, string? at)
    {
        if (at is not null)
        {
            // Invariant, like every number Cueline reads: "2,5" must not mean twenty-five anywhere.
            if (!double.TryParse(at, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) || seconds < 0)
                throw new RenderException($"'--at {at}' is not a moment in a film. Say it in seconds: --at 2.5");

            return seconds;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(film))!;
        var root = ProjectRoot.Find(folder) ?? ProjectRoot.Find(Directory.GetCurrentDirectory());

        return (root is null ? null : ProjectConfig.Load(root).Look.Poster?.At)
            ?? throw new RenderException(
                "Which frame? Say so with --at <seconds>, or set \"look.poster.at\" in the project's cueline.json.");
    }
}
