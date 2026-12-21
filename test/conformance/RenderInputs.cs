namespace Cueline.Conformance;

/// <summary>
/// Everything the renderer was told besides the three files, frozen with them as <c>render.json</c>.
/// <para>
/// None of it is in the story, and two of the numbers cannot be worked out again later: where the
/// clapperboard was is measured in a video that is not kept, and how long the card lasts comes from
/// a configuration that may since have changed. Without them the frozen files would not be enough
/// to cut the same film twice.
/// </para>
/// </summary>
/// <param name="ParagraphPauseMs">The silence between two paragraphs of one step.</param>
/// <param name="Width">The picture's width, which a close-up is framed against.</param>
/// <param name="Height">The picture's height.</param>
/// <param name="LeadInMs">How long the card at the head of the film lasted, per language; zero when there was none.</param>
/// <param name="Slates">Where the clapperboard was found in each take's video, per language, by take number.</param>
public sealed record RenderInputs(
    int ParagraphPauseMs,
    int Width,
    int Height,
    Dictionary<string, int> LeadInMs,
    Dictionary<string, Dictionary<int, int>> Slates)
{
    /// <summary>What this file is called inside a case.</summary>
    public const string FileName = "render.json";
}
