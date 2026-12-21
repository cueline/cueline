using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Cut
{
    /// <summary>
    /// What a variant's film is called: the film's own name and the variant's, <c>&lt;film&gt;-&lt;variant&gt;</c>,
    /// so it sits beside the film it was cut from — or the film's own name when there is no variant.
    /// </summary>
    internal static string VariantName(string film, string? variant)
        => variant is null ? film : $"{film}-{variant}";

    /// <summary>
    /// What a variant's film is called where its settings place it: <c>&lt;film&gt;-&lt;variant&gt;</c> when
    /// that is where the film itself goes, so the two never take each other's place; the name it was
    /// placed under when the variant moves it elsewhere.
    /// </summary>
    internal static string VariantName(FilmFile placed, FilmFile film, string? variant)
        => variant is not null
           && string.Equals(Path.GetFullPath(placed.Folder), Path.GetFullPath(film.Folder), StringComparison.OrdinalIgnoreCase)
           && string.Equals(placed.Name, film.Name, StringComparison.OrdinalIgnoreCase)
            ? VariantName(placed.Name, variant)
            : placed.Name;

    /// <summary>
    /// Stops a variant whose name cannot be part of a file name, before anything is cut: it names the
    /// variant's film.
    /// </summary>
    internal static void CheckVariantName(string? variant)
    {
        if (variant is null)
            return;

        // Nor a '.': a variant's files are told apart by what follows the first '.' after its name.
        if (string.IsNullOrWhiteSpace(variant) || variant.Trim() != variant || variant.IndexOfAny(UnsafeInName) >= 0)
            throw new RenderException(
                $"The variant \"{variant}\" cannot be cut: its name is part of its film's name, " +
                "so it cannot hold spaces, a '.' or any of / \\ : * ? \" < > |. Rename it in \"variants\" of cueline.json.");
    }

    private static readonly char[] UnsafeInName =
        [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '*', '?', '"', '<', '>', '|', ' ', '.'];

    /// <summary>
    /// Takes away what an earlier cut of this variant left — every file named <c>&lt;name&gt;.*</c>: its
    /// film, subtitles, chapters, poster, manifest and versions in any format, asked for now or not —
    /// and nothing else: the film it is a variant of, and every other variant, stay.
    /// </summary>
    internal static void ClearVariant(string into, string name)
    {
        if (!Directory.Exists(into))
            return;

        var own = new Regex(
            $@"^{Regex.Escape(name)}\..+$", RegexOptions.CultureInvariant);

        foreach (var file in Directory.EnumerateFiles(into).Where(f => own.IsMatch(Path.GetFileName(f))).ToList())
            File.Delete(file);
    }
}
