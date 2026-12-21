namespace Cueline.Artifacts;

/// <summary>
/// Where things live: <c>"paths": { "films": ..., "cache": ..., "assets": ..., "scripts": ... }</c>.
/// <para>
/// Each is relative to the project — the folder <c>cueline.json</c> is in — or absolute, and each
/// may be left out. Left out, a project keeps everything of Cueline's in one folder, <c>.cueline</c>,
/// beside <c>cueline.json</c>, and its finished films in <c>artifacts/films</c> at the root of the
/// repository. See <see cref="ProjectPaths"/>.
/// </para>
/// </summary>
internal sealed record PathsEntry
{
    /// <summary>
    /// Where finished films go, one folder per story and language below it. Left out:
    /// <c>artifacts/films</c> at the root of the repository the project is in.
    /// </summary>
    public string? Films { get; init; }

    /// <summary>
    /// Where Cueline keeps what it can make again: its working files, spoken clips and temporary
    /// files. Never committed. Left out: <c>.cueline/cache</c>.
    /// </summary>
    public string? Cache { get; init; }

    /// <summary>
    /// Where the pictures, pages and animations stories use are kept — title boards, slides, logos.
    /// Committed. Left out: <c>.cueline/assets</c>. Other settings name it as <c>{assets}</c>.
    /// </summary>
    public string? Assets { get; init; }

    /// <summary>
    /// Where helper scripts are kept — a speech engine's wrapper, say. Committed. Left out:
    /// <c>.cueline/scripts</c>. An engine's arguments name it as <c>{scripts}</c>.
    /// </summary>
    public string? Scripts { get; init; }

    /// <summary>
    /// What a finished film is called and where below <see cref="Films"/> it goes: a pattern with
    /// <c>{slug}</c>, <c>{lang}</c> and <c>{number}</c> (the story's place in its line, ordered by
    /// <c>Order</c>, from two digits up — see <see cref="StoryNumbering"/>), the last part being the file's name. Left out: <see cref="FilmFiles.DefaultPattern"/>,
    /// <c>{slug}/{lang}/{slug}-{lang}</c>. See <see cref="FilmFiles"/>.
    /// </summary>
    public string? Film { get; init; }
}
