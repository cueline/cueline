using System.Net;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

internal static partial class Dressing
{
    /// <summary>And the captions under insets.</summary>
    internal const string CaptionFolder = "captions";

    /// <summary>
    /// The line under one step's inset, photographed at the inset's width on a card of the frame's
    /// colour. Once per story rather than per language: a caption is what is the same in every
    /// language — a setting's name, a file, a selector — and the words belong in the narration.
    /// </summary>
    internal static async Task<string> CaptionAsync(string text, string background, int step, string into, int width)
    {
        var hex = InsetPlaces.Hex(background);
        var html = Template("inset-caption.html")
            .Replace("{title}", WebUtility.HtmlEncode(text), StringComparison.Ordinal)
            .Replace("{background}", "#" + hex, StringComparison.Ordinal)
            .Replace("{color}", Readable(hex), StringComparison.Ordinal)
            .Replace("{language}", "und", StringComparison.Ordinal);

        var folder = Path.Combine(into, CaptionFolder);
        var source = Path.Combine(folder, StepFiles.Named(step, ".html"));
        var picture = Path.Combine(folder, StepFiles.Named(step, ".png"));

        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(source, html);

        await Photographer.ShootAsync(
            Photographer.UrlFor(source), picture, Math.Max(width, 64), CaptionViewportHeight, ".caption", transparent: false);

        return picture;
    }

    /// <summary>Tall enough for a caption of a few lines; the picture is clipped to the caption anyway.</summary>
    private const int CaptionViewportHeight = 600;

    /// <summary>Dark type on a light card and light type on a dark one.</summary>
    private static string Readable(string hex) => HexColor.Luminance(hex) > 150 ? "#1f2328" : "#f6f8fa";
}
