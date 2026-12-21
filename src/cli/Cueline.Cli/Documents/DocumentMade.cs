namespace Cueline.Cli.Documents;

/// <summary>What film_from_document made.</summary>
/// <param name="Slug">The film's slug: what render and open_film take.</param>
/// <param name="Story">The story file.</param>
/// <param name="Boards">The folder of the board pages.</param>
/// <param name="Languages">The languages the film is made in.</param>
/// <param name="Without">The project's languages with no document beside the first: no film in them.</param>
/// <param name="Plan">The boards, in the first language: what to show the person before rendering.</param>
internal sealed record DocumentMade(
    string Slug, string Story, string Boards, IReadOnlyList<string> Languages, IReadOnlyList<string> Without, IReadOnlyList<BoardPlan> Plan);
