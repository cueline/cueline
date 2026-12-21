namespace Cueline.Cli.Commands;

/// <summary>One story, as <c>cueline stories --json</c> lists it.</summary>
/// <param name="Slug">What it publishes as.</param>
/// <param name="Type">
/// The class it is read from, with its namespace — what a test filter names — or <c>null</c> for a story
/// played through <c>"test.command"</c>, which is no .NET class.
/// </param>
/// <param name="Class">The class's own name, which is what its source file declares, or <c>null</c> as <paramref name="Type"/>.</param>
/// <param name="Titles">The film's title in each language.</param>
/// <param name="Languages">The languages it speaks.</param>
/// <param name="PerLanguage">Whether it is filmed once per language.</param>
/// <param name="Order">Where it stands among the stories.</param>
/// <param name="Steps">How many numbered steps it has.</param>
/// <param name="Chapters">The steps that open a chapter, and the chapter's title in each language.</param>
internal sealed record ListedStory(
    string Slug,
    string? Type,
    string? Class,
    IReadOnlyDictionary<string, string> Titles,
    IReadOnlyList<string> Languages,
    bool PerLanguage,
    int Order,
    int Steps,
    IReadOnlyList<ListedChapter> Chapters);
