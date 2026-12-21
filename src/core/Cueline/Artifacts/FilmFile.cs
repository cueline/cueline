namespace Cueline.Artifacts;

/// <summary>Where one finished film goes: its folder, and its name without an extension.</summary>
/// <param name="Folder">The folder, absolute: everything of this film's — its subtitles, guide, poster — goes in it.</param>
/// <param name="Name">The film's name without the extension: <c>&lt;Name&gt;.mp4</c>, <c>&lt;Name&gt;.vtt</c>.</param>
internal sealed record FilmFile(string Folder, string Name)
{
    /// <summary>What the WebVTT subtitles' name ends in.</summary>
    public const string Subtitles = ".vtt";

    /// <summary>What the SubRip subtitles' name ends in.</summary>
    public const string SubRip = ".srt";

    /// <summary>What the poster's name ends in: a folder of films holds more than one.</summary>
    public const string Poster = ".poster.png";

    /// <summary>What the YouTube chapters' name ends in.</summary>
    public const string Chapters = ".chapters.txt";

    /// <summary>What the description's name ends in.</summary>
    public const string Description = ".description.txt";

    /// <summary>The film itself: <c>&lt;Folder&gt;/&lt;Name&gt;.mp4</c>.</summary>
    public string Film => Beside(".mp4");

    /// <summary>A file of this film's beside it: <c>Beside(".vtt")</c> is <c>&lt;Folder&gt;/&lt;Name&gt;.vtt</c>.</summary>
    public string Beside(string suffix) => Path.Combine(Folder, Name + suffix);
}
