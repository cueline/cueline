using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Takes a still of an HTML page and writes a PNG.
/// <para>
/// Here because the things a film carries that no application drew — the card at the head, the mark
/// in the corner — are written as HTML and photographed, and because anyone making their own wants
/// the same. ffmpeg can draw neither without a build that has freetype and a font found by path.
/// </para>
/// </summary>
internal static class Shoot
{
    /// <inheritdoc cref="Shoot"/>
    public static async Task<int> RunAsync(string page, string output, string[] rest)
    {
        if (!File.Exists(page))
            throw new RenderException($"There is no page at '{Path.GetFullPath(page)}'.");

        await Photographer.ShootAsync(
            Photographer.UrlFor(page),
            output,
            Size(rest, "--width", 1280),
            Size(rest, "--height", 720),
            Arguments.Option(rest, "--select"),
            rest.Contains("--transparent"));

        Console.WriteLine($"shot  {Path.GetFullPath(output)}");

        return 0;
    }


    private static int Size(string[] rest, string name, int fallback)
        => int.TryParse(Arguments.Option(rest, name), out var value) && value > 0 ? value : fallback;
}
