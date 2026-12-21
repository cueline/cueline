namespace Cueline.Artifacts;

/// <summary>
/// Every story a project has, as its tests list them on a listing run (<c>CUELINE_LIST</c>) — what
/// <c>cueline stories</c> shows for a project whose stories are not in a .NET assembly.
/// <para>
/// A .NET assembly needs no such file: its stories are found by reading it. Tests in another language
/// cannot be read from outside, so they say what they have.
/// </para>
/// </summary>
internal sealed record StoriesDocument(
    string Cueline,
    IReadOnlyList<StoryEntry> Stories)
{
    /// <summary>Name this file always has, in the folder <c>CUELINE_OUT</c> names on a listing run.</summary>
    public const string FileName = "stories.json";
}
