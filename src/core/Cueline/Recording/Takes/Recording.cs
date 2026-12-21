namespace Cueline;

/// <summary>
/// Whether this run is being filmed.
/// <para>
/// The same story runs far more often as a plain test than as a film, and a test run has no reason
/// to leave video behind, inject a cursor into the application, or move at human speed. So filming
/// is asked for rather than assumed — by the command line when it is making a film, and by nobody
/// the rest of the time.
/// </para>
/// </summary>
public static class Recording
{
    /// <summary>What the command line sets to ask for a recording.</summary>
    public const string VariableName = Artifacts.ContractEnvironment.Record;

    /// <summary>What the command line sets to say which language is being filmed.</summary>
    public const string LanguageVariableName = Artifacts.ContractEnvironment.Language;

    /// <summary>
    /// The language this recording is for, or <c>null</c> when one recording serves all of them.
    /// Only ever set for a story whose interface is translated.
    /// </summary>
    /// <exception cref="CuelineException">The variable is set to something that is not a language code.</exception>
    public static string? Language => LanguageFrom(Environment.GetEnvironmentVariable(LanguageVariableName));

    /// <summary>
    /// The language <paramref name="value"/> names, or <c>null</c> when it is empty. It becomes a folder
    /// under the story's own, so anything but a language code — a path, <c>..</c> — is refused rather
    /// than followed out of that folder.
    /// </summary>
    /// <exception cref="CuelineException"><paramref name="value"/> is not a language code.</exception>
    internal static string? LanguageFrom(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return null;

        if (!Artifacts.LanguageCode.IsValid(value))
            throw new CuelineException($"{LanguageVariableName} is '{value}', which is not a language code.");

        return value;
    }

    /// <summary>What the command line sets to ask for a measuring run.</summary>
    public const string MeasureVariableName = Artifacts.ContractEnvironment.Measure;

    /// <summary>
    /// Whether this run exists only to find out how long each action takes.
    /// <para>
    /// It plays the story at the speed a viewer would see, because that is the speed being
    /// measured — but with no camera, no cursor drawn into the page and no waiting for a narrator
    /// who has nothing to say yet.
    /// </para>
    /// </summary>
    public static bool Measuring => IsSet(MeasureVariableName);

    /// <summary>Whether anything should be recorded at all.</summary>
    public static bool Requested => IsSet(VariableName);

    /// <summary>What the command line sets to ask for the guide's pictures alone, without a film.</summary>
    public const string FramesVariableName = Artifacts.ContractEnvironment.Frames;

    /// <summary>
    /// Whether this run photographs every step for the written guide instead of being filmed —
    /// <c>cueline render --frames-only</c>.
    /// <para>
    /// Drawn like a film — the cursor, the light, every cover — because the pictures are meant to look
    /// like the film's, but with nothing recorded and no narrator to wait for: quick, and free of any
    /// speech engine, which is what lets a build refresh the guide on every commit.
    /// </para>
    /// </summary>
    public static bool Frames => IsSet(FramesVariableName) && !Requested && !Measuring;

    /// <summary>
    /// Where a frames-only run writes — its pictures in <c>stills/</c> and <c>stills.json</c> — or
    /// <c>null</c> when this run is not one. The story's folder, or that language's when the picture
    /// differs between languages.
    /// </summary>
    internal static string? FramesFolderFor(string slug, string from)
        => Frames ? FolderFor(slug, from) : null;

    private static bool IsSet(string name)
        => Artifacts.ContractEnvironment.IsSet(Environment.GetEnvironmentVariable(name));

    /// <summary>
    /// Where a story's recording belongs, or <c>null</c> when nobody asked for one. Beside the rest
    /// of that story's artifacts, so the process that cuts the film finds it without being told.
    /// </summary>
    internal static string? DirectoryFor(string slug, string from)
        => Requested ? Path.Combine(FolderFor(slug, from), Artifacts.ContractEnvironment.RecordFolder) : null;

    /// <summary>
    /// Where this run's own files go: the story's folder, or a folder per language when the picture
    /// differs between them. Keeping each language's recording and timeline apart is what lets one
    /// story produce genuinely different films rather than one film with several voices.
    /// </summary>
    internal static string FolderFor(string slug, string from)
    {
        var artifacts = ProjectRoot.ArtifactsFor(slug, from);

        return Language is { } language ? Path.Combine(artifacts, language) : artifacts;
    }
}
