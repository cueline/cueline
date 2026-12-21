using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>What a story's cut reads once and every language's film is cut with: see <see cref="Cut.CutAsync(Workspace, string, Language?, IReadOnlyList{string}, string?, string?, bool, CancellationToken)"/>.</summary>
/// <param name="Workspace">The project.</param>
/// <param name="Slug">The story.</param>
/// <param name="Variant">The variant cut, or <c>null</c> for the film itself.</param>
/// <param name="Strict">Whether a film that does not run smoothly fails.</param>
/// <param name="Exports">The documentation sites the guide is exported for.</param>
/// <param name="Folder">The story's work folder.</param>
/// <param name="Told">The story as it was told, before the spelling of the brand.</param>
/// <param name="Steps">The story as it is read: subtitles, chapters, the guide.</param>
/// <param name="Config">The story's settings, with the variant laid over them.</param>
/// <param name="Main">The film's own settings, without the variant.</param>
/// <param name="Formats">The versions for feeds.</param>
/// <param name="Films">Where the films go.</param>
/// <param name="MainFilms">Where the film itself goes, when a variant goes elsewhere.</param>
/// <param name="Number">The film's number in its line, or <c>null</c>.</param>
/// <param name="Brand">The brand the film is dressed with.</param>
/// <param name="Position">Where the film stands in its line, or <c>null</c>.</param>
/// <param name="Others">The other films of its line, whose files stay.</param>
/// <param name="Voice">The narration, or <c>null</c> for a silent film.</param>
/// <param name="Guide">The guide's writer.</param>
/// <param name="SlateCheck">How the finished film is looked at for the clapperboard.</param>
/// <param name="SecretScan">How the finished film is read for secrets.</param>
/// <param name="InsetLook">How insets are drawn.</param>
/// <param name="ClipFiles">The clips the same in every language.</param>
/// <param name="ClipLengths">Their lengths, in milliseconds.</param>
/// <param name="Captions">The insets' captions.</param>
/// <param name="Music">The music under the film, or <c>null</c>.</param>
/// <param name="OpeningVideo">The project's video before the film, or <c>null</c>.</param>
/// <param name="ClosingVideo">The project's video after the film, or <c>null</c>.</param>
internal sealed record StoryCut(
    Workspace Workspace,
    StorySlug Slug,
    string? Variant,
    bool Strict,
    IReadOnlyList<string> Exports,
    string Folder,
    StepsDocument Told,
    StepsDocument Steps,
    ProjectConfig Config,
    ProjectConfig Main,
    IReadOnlyList<SocialFormat> Formats,
    ProjectPaths Films,
    ProjectPaths MainFilms,
    string? Number,
    BrandStyle Brand,
    string? Position,
    IReadOnlyList<string>? Others,
    VoiceDocument? Voice,
    Guide Guide,
    string SlateCheck,
    string SecretScan,
    InsetLook InsetLook,
    IReadOnlyDictionary<int, string> ClipFiles,
    IReadOnlyDictionary<int, int> ClipLengths,
    IReadOnlyDictionary<int, string> Captions,
    MusicOptions? Music,
    DressingVideoOptions? OpeningVideo,
    DressingVideoOptions? ClosingVideo);
