using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>What <c>cueline render</c> is asked to do with a film, read once from its options.</summary>
internal sealed record RenderOptions
{
    /// <summary><c>--lang</c>: one language instead of every one.</summary>
    public Language? Language { get; init; }

    /// <summary><c>--silent</c>: skip the narration.</summary>
    public bool Silent { get; init; }

    /// <summary>Time the actions first; <c>--no-measure</c> turns it off.</summary>
    public bool Measure { get; init; } = true;

    /// <summary><c>--frames-only</c>: the stills and the guide only.</summary>
    public bool FramesOnly { get; init; }

    /// <summary><c>--export</c>: documentation sites to export each guide for, checked: see <see cref="Guide.ExportFlavours"/>.</summary>
    public IReadOnlyList<string> Flavours { get; init; } = [];

    /// <summary><c>--isolated</c>: record in Windows Sandbox.</summary>
    public bool Isolated { get; init; }

    /// <summary><c>--formats</c>: the versions for feeds, overriding <c>"encoding.formats"</c>.</summary>
    public string? Formats { get; init; }

    /// <summary><c>--variant</c>: the variant to cut, or <c>null</c> for the film itself.</summary>
    public string? Variant { get; init; }

    /// <summary><c>--strict</c>: fail a film that does not run smoothly instead of keeping it with a warning.</summary>
    public bool Strict { get; init; }

    /// <summary>The options in <paramref name="rest"/>; a misspelt export site stops here, before anything runs.</summary>
    public static RenderOptions Parse(string[] rest) => new()
    {
        Language = Arguments.Language(rest, "--lang"),
        Silent = rest.Contains("--silent"),
        Measure = !rest.Contains("--no-measure"),
        FramesOnly = rest.Contains("--frames-only"),
        Flavours = Guide.Flavours(Arguments.Options(rest, "--export")),
        Isolated = rest.Contains("--isolated"),
        Formats = Arguments.Option(rest, "--formats"),
        Variant = Arguments.Option(rest, "--variant"),
        Strict = rest.Contains("--strict"),
    };
}
