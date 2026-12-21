namespace Cueline.Artifacts;

/// <summary>The brand's fonts, as CSS names a family, or <c>null</c> for Cueline's own.</summary>
internal sealed record BrandFontsEntry
{
    /// <summary>For titles.</summary>
    public string? Heading { get; init; }

    /// <summary>For everything else.</summary>
    public string? Body { get; init; }
}
