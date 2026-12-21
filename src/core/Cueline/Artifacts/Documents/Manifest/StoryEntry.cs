namespace Cueline.Artifacts;

/// <summary>One story: what it publishes as, and where it stands in the series.</summary>
/// <param name="Slug">What the story publishes as — what <c>cueline render &lt;slug&gt;</c> is given.</param>
/// <param name="Order">Where it stands among the others, or absent for no particular place.</param>
/// <param name="Title">What it is called, in the project's first language, or absent.</param>
/// <param name="Line">The line of films it is in (<c>"lines"</c> in cueline.json), or absent for the default line.</param>
/// <param name="Meta">
/// What it says about itself — what <c>[CuelineMeta]</c> says in .NET — name to value as text, or absent
/// for nothing. Checked by <c>cueline stories</c> against <c>"meta"</c> in cueline.json.
/// </param>
/// <param name="Settings">
/// The settings of cueline.json it changes for its own film, dotted key to value as text — what
/// <c>[CuelineSetting]</c> says in .NET — or absent for none. See <see cref="ConfigLayers.ParseSetting"/>.
/// </param>
internal sealed record StoryEntry(
    string Slug,
    int? Order = null,
    string? Title = null,
    string? Line = null,
    IReadOnlyDictionary<string, string?>? Settings = null,
    IReadOnlyDictionary<string, string>? Meta = null);
