namespace Cueline.Artifacts;

/// <summary>
/// Reads and writes what a frames-only run photographed. See <see cref="StillsDocument"/>.
/// </summary>
internal static class StillsFile
{
    /// <summary>Name this file always has, in the run's own folder — beside where a timeline would be.</summary>
    public const string FileName = StillsDocument.FileName;

    /// <summary>The folder, beside this file, the pictures are in.</summary>
    public const string Folder = "stills";

    /// <summary>Where one step's whole screen is written, relative to the run's folder.</summary>
    public static string ScreenFileFor(int step) => $"{Folder}/{ScreenName(step)}";

    /// <summary>Where one step's control is written, relative to the run's folder.</summary>
    public static string ControlFileFor(int step) => $"{Folder}/{ControlName(step)}";

    /// <summary>The name of one step's whole-screen picture, in whichever folder holds it.</summary>
    internal static string ScreenName(int step) => StepFiles.Named(step, ".png");

    /// <summary>The name of one step's control picture, in whichever folder holds it.</summary>
    internal static string ControlName(int step) => StepFiles.Named(step, "-control.png");

    /// <summary>Matches every step picture in a folder, screens and controls alike.</summary>
    internal const string PicturePattern = "step-*.png";

    /// <summary>Where a picture named relative to the run's folder lies on this machine.</summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="relative">The picture's name as this file writes it, with forward slashes.</param>
    internal static string PathIn(string run, string relative)
        => Path.Combine(run, relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Writes what a frames-only run took, and returns where it landed.</summary>
    public static string Write(Timeline timeline, string directory)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        return Json.Write(Describe(timeline), directory, FileName);
    }

    /// <summary>Renders the file's contents without touching the disk.</summary>
    public static string ToJson(Timeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        return Json.ToText(Describe(timeline));
    }

    /// <summary>
    /// Empties the pictures an earlier run left. A picture with the right name and the wrong content
    /// would go into the guide without anybody noticing — and a story with fewer steps leaves some.
    /// </summary>
    public static void Clear(string directory)
    {
        var folder = Path.Combine(directory, Folder);

        if (!Directory.Exists(folder))
            return;

        foreach (var old in Directory.EnumerateFiles(folder, PicturePattern))
            File.Delete(old);
    }

    private static StillsDocument Describe(Timeline timeline) => new(
        Json.FormatVersion,
        [.. timeline.Steps.Select(s => new StillEntry(s.Number, s.Still?.File, s.Still?.Control))]);
}
