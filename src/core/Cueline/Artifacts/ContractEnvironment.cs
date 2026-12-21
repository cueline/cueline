namespace Cueline.Artifacts;

/// <summary>
/// The environment variables of the recording contract: how <c>cueline render</c> tells a test what
/// to do and where to write, in any language. Described for people in <c>docs/contract</c> and for
/// machines in <c>docs/contract/environment.schema.json</c>; a test holds the three to each other.
/// <para>
/// A flag is set when its value is anything but empty, <c>0</c> or <c>false</c>. A folder is always an
/// absolute path, and exists by the time the test starts.
/// </para>
/// <para>
/// The .NET runtime finds the folders on its own, by walking up to <c>cueline.json</c> from the test's
/// build output, so it reads only the flags and the language. The folders are there for tests written
/// in any other language, which have no build output to walk up from.
/// </para>
/// </summary>
internal static class ContractEnvironment
{
    /// <summary>The folder of a filmed run's video, inside the story's (or language's) working folder.</summary>
    public const string RecordFolder = "record";

    /// <summary>Flag: film this run — write a recording and <c>timeline.json</c>.</summary>
    public const string Record = "CUELINE_RECORD";

    /// <summary>Flag: play once unfilmed at a viewer's pace and write <c>actions.json</c>.</summary>
    public const string Measure = "CUELINE_MEASURE";

    /// <summary>Flag: photograph every step for the written guide and write <c>stills.json</c>; no film.</summary>
    public const string Frames = "CUELINE_FRAMES";

    /// <summary>
    /// Flag: write <c>steps.json</c> — the story as it reads — and play nothing. Only ever asked of a
    /// project whose stories are not in a .NET assembly; the .NET runtime is read without being run.
    /// </summary>
    public const string Describe = "CUELINE_DESCRIBE";

    /// <summary>
    /// Flag: write <c>stories.json</c> — every story the project has — into <see cref="Out"/> and play
    /// nothing. Asked by <c>cueline stories</c> without an assembly.
    /// </summary>
    public const string List = "CUELINE_LIST";

    /// <summary>The language being filmed, for a story filmed once per language; absent otherwise.</summary>
    public const string Language = "CUELINE_LANG";

    /// <summary>The slug of the story to play. Absent only on a listing run.</summary>
    public const string Story = "CUELINE_STORY";

    /// <summary>
    /// The story's working folder: where <c>steps.json</c>, <c>voice.json</c> and <c>actions.json</c>
    /// are. On a listing run, the folder above every story's.
    /// </summary>
    public const string Work = "CUELINE_WORK";

    /// <summary>
    /// This run's own folder: <see cref="Work"/>, or the language's folder under it when the story is
    /// filmed per language. <c>timeline.json</c>, <c>stills.json</c>, <c>redactions.json</c> and the
    /// <c>record/</c> folder of videos go here.
    /// </summary>
    public const string Out = "CUELINE_OUT";

    /// <summary>The project: the folder <c>cueline.json</c> is in.</summary>
    public const string Project = "CUELINE_PROJECT";

    /// <summary>
    /// Flag, for the whole machine inside Windows Sandbox only: the story is played by
    /// <c>cueline render --isolated</c>, inside the Sandbox. Set by the bootstrap before anything is
    /// installed, so the application under test sees it too. Not part of <see cref="SetForTests"/>:
    /// isolation plays a .NET assembly, never a <c>"test.command"</c>.
    /// </summary>
    public const string Sandbox = "CUELINE_SANDBOX";

    /// <summary>
    /// Every variable <c>cueline render</c> sets for a test, in the order the contract lists them.
    /// </summary>
    public static IReadOnlyList<string> SetForTests { get; } =
        [Record, Measure, Frames, Describe, List, Language, Story, Work, Out, Project];

    /// <summary>
    /// Whether a flag's value means "set": anything but empty, <c>0</c> or <c>false</c>.
    /// </summary>
    public static bool IsSet(string? value)
        => value is { Length: > 0 }
            && !value.Equals("0", StringComparison.Ordinal)
            && !value.Equals("false", StringComparison.OrdinalIgnoreCase);
}
