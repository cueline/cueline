namespace Cueline;

/// <summary>
/// What a small picture in the corner of a step shows: a file, a short clip, or something
/// photographed while the story runs.
/// <para>
/// Files are named the way every other setting names one: <c>"{assets}/look-dim.png"</c>, an
/// absolute path, or a bare name such as <c>"look-dim.png"</c>, which is looked for in the project's
/// assets folder (<c>paths.assets</c>, <c>.cueline/assets</c> unless the project says otherwise).
/// That is where a board, a slide or an animation an assistant made for the film belongs.
/// </para>
/// <para>
/// A picture taken during the run is the other kind: <see cref="Capture"/> is handed a function
/// that is called after the step's action, while the recording runs, and returns a picture. The
/// browser package adds <c>InsetSource.Element(…)</c> and <c>InsetSource.Screen(…)</c> on top of it,
/// which photograph a part of a page with the element in question boxed.
/// </para>
/// </summary>
public sealed class InsetSource
{
    /// <summary>
    /// Room around an element photographed on its own, in pixels, when nobody says — in every engine.
    /// Small on purpose: more than this and the picture fills up with half of whatever sits next to it.
    /// </summary>
    public const int DefaultPadding = 20;

    /// <summary>File extensions read as a video rather than as a still.</summary>
    private static readonly string[] VideoExtensions = [".mp4", ".webm", ".mov", ".mkv", ".gif", ".m4v", ".avi"];

    private InsetSource(InsetSourceKind kind, string? file, Func<Task<InsetPicture>>? take, Func<IScene, Task<InsetPicture>>? takeOn = null)
    {
        Kind = kind;
        File = file;
        Take = take;
        TakeOn = takeOn ?? (take is null ? null : _ => take());
    }

    /// <summary>Which kind of source this is.</summary>
    public InsetSourceKind Kind { get; }

    /// <summary>The file, as the story named it, for <see cref="InsetSourceKind.Image"/> and <see cref="InsetSourceKind.Video"/>.</summary>
    public string? File { get; }

    /// <summary>
    /// What takes the picture, for <see cref="InsetSourceKind.Capture"/>. Never called while the
    /// story is being read — only during a filmed run, right after the step's action.
    /// </summary>
    public Func<Task<InsetPicture>>? Take { get; }

    /// <summary>
    /// What takes the picture, handed the scene the story is playing on — for every
    /// <see cref="InsetSourceKind.Capture"/>, whichever way it was made. <see cref="Take"/> is the same
    /// function for one made with <see cref="Capture"/>, and <c>null</c> for one made with
    /// <see cref="CaptureOn"/>, which cannot take a picture without its scene.
    /// </summary>
    public Func<IScene, Task<InsetPicture>>? TakeOn { get; }

    /// <summary>A still picture from a file. See <see cref="InsetSource"/> for how it is found.</summary>
    public static InsetSource Image(string file) => new(InsetSourceKind.Image, Named(file), null);

    /// <summary>
    /// A short video from a file — mp4, webm, mov or an animated gif. Looped for as long as the step
    /// lasts and played without its own sound: the narration is the sound.
    /// </summary>
    public static InsetSource Video(string file) => new(InsetSourceKind.Video, Named(file), null);

    /// <summary>
    /// A file, read as a video or a still by its extension — what a plain string becomes when it is
    /// handed to <see cref="Step.Inset"/>.
    /// </summary>
    public static InsetSource FromFile(string file)
    {
        var named = Named(file);

        return VideoExtensions.Contains(Path.GetExtension(named), StringComparer.OrdinalIgnoreCase)
            ? new(InsetSourceKind.Video, named, null)
            : new(InsetSourceKind.Image, named, null);
    }

    /// <summary>
    /// A picture taken while the story runs, right after the step's action.
    /// <para>
    /// The function is the only thing here that touches the screen, and like a step's action it is
    /// never called while the story is being read. It runs on filmed runs only — a plain test run
    /// has nobody to show the picture to.
    /// </para>
    /// </summary>
    public static InsetSource Capture(Func<Task<InsetPicture>> take)
        => new(InsetSourceKind.Capture, null, take ?? throw new ArgumentNullException(nameof(take)));

    /// <summary>
    /// A picture taken while the story runs, by a function handed the scene the story plays on — for a
    /// driver whose way of naming an element does not carry its browser with it (a Selenium <c>By</c>),
    /// so the picture is taken in whatever browser the scene is on by then. Otherwise as
    /// <see cref="Capture"/>.
    /// </summary>
    public static InsetSource CaptureOn(Func<IScene, Task<InsetPicture>> take)
        => new(InsetSourceKind.Capture, null, null, take ?? throw new ArgumentNullException(nameof(take)));

    /// <summary>A file named by a plain string. See <see cref="FromFile"/>.</summary>
    public static implicit operator InsetSource(string file) => FromFile(file);

    /// <summary>A file named by a plain string, for languages without implicit conversions. See <see cref="FromFile"/>.</summary>
    public static InsetSource FromString(string file) => FromFile(file);

    private static string Named(string file)
    {
        if (string.IsNullOrWhiteSpace(file))
            throw new ArgumentException(
                "An inset needs a file to show. Name it relative to the project's assets folder, " +
                "with {assets}, or as an absolute path.",
                nameof(file));

        return file.Trim();
    }
}
