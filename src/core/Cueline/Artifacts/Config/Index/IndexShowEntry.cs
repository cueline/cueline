namespace Cueline.Artifacts;

/// <summary>What the index shows of every film.</summary>
internal sealed record IndexShowEntry
{
    /// <summary>The films themselves.</summary>
    public bool Films { get; init; } = true;

    /// <summary>Every variant cut of a film beside it.</summary>
    public bool Variants { get; init; } = true;

    /// <summary>The vertical and square versions beside it.</summary>
    public bool Formats { get; init; } = true;

    /// <summary>Links to its subtitles.</summary>
    public bool Subtitles { get; init; } = true;

    /// <summary>The guide's pictures of every step, with its chapter and what is said over it.</summary>
    public bool Frames { get; init; } = true;

    /// <summary>Its poster, as the picture of the film.</summary>
    public bool Posters { get; init; } = true;

    /// <summary>
    /// A link beside every film and every folder of <c>"extra"</c> that opens the folder the file is in.
    /// A plain link to the folder, because a page cannot start Explorer: opened from disk, the browser
    /// lists the folder and its files; served from a web server, the server decides. Off unless turned on.
    /// </summary>
    public bool Folders { get; init; }
}
