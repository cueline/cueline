namespace Cueline.Render;

/// <summary>
/// A chapter of the finished film: its title and the moment it starts.
/// </summary>
/// <param name="Title">What the chapter is called, in the film's language.</param>
/// <param name="StartMs">When it starts, in the finished film.</param>
internal sealed record FilmChapter(string Title, int StartMs);
