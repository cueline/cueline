namespace Cueline.Render.Scan;

/// <summary>Something that reads the text in a picture, line by line.</summary>
internal interface ITextReader
{
    /// <summary>What reads it, for the report: <c>Windows OCR (en-US)</c>.</summary>
    string Name { get; }

    /// <summary>The lines of text in the picture, top to bottom.</summary>
    Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken);
}
