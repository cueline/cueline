namespace Cueline.Artifacts;

/// <summary>
/// How long each step's action takes, measured by running the story once without filming it.
/// <para>
/// It exists so that a step can wait <b>before</b> acting rather than after. With only the length
/// of the sentence known, the click happens at once and the viewer then watches a still screen
/// while the narrator finishes. With the length of the action known too, the narrator starts, the
/// action runs, and the two finish together — which is how someone explaining something actually
/// does it.
/// </para>
/// <para>
/// <see cref="Story"/> is the fingerprint of the story these measurements were taken from. Change
/// a step and they are no longer about this story, so they are taken again. Nothing warns about
/// stale measurements because nothing has to: they are simply not used.
/// </para>
/// <para>
/// <b>Measurements do not travel.</b> A build machine is not as fast as a laptop, and this file
/// lives among a run's working files for that reason — never committed, never shared.
/// </para>
/// </summary>
internal sealed record ActionsDocument(
    string Cueline,
    string Story,
    IReadOnlyDictionary<string, int> Steps);
