using System.Globalization;

using Cueline.Artifacts;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

internal sealed partial class Guide
{
    /// <summary>The steps a film's guide shows, in the film's order, each with its pictures.</summary>
    private static List<GuideStep> From(FilmPlan plan, string frames = FrameFolder)
    {
        var pictures = Pictures(plan, frames);

        return [.. plan.Frames.Select(frame => new GuideStep(frame.N, pictures[frame.N]))];
    }

    /// <summary>
    /// Empties the page's picture folder and makes sure it is there. A picture left over from an
    /// earlier render has the right name and the wrong content, and the page would show it without
    /// anybody noticing.
    /// </summary>
    private static void EmptyFrameFolder(string outputDirectory, string frames)
    {
        var folder = Path.Combine(outputDirectory, frames);

        if (Directory.Exists(folder))
        {
            foreach (var old in Directory.EnumerateFiles(folder, StillsFile.PicturePattern))
                File.Delete(old);
        }

        Directory.CreateDirectory(folder);
    }

    private static void Copy(string fromDirectory, string relative, string outputDirectory, string to)
    {
        var source = Local(fromDirectory, relative);

        if (!File.Exists(source))
            throw new RenderException(
                $"The still '{relative}' named in {StillsDocument.FileName} is not in '{fromDirectory}'. Run " +
                "'cueline render --frames-only' again — the pictures and the file naming them belong to the same run.");

        File.Copy(source, Local(outputDirectory, to), overwrite: true);
    }

    /// <summary>
    /// Pulls one picture per step out of the finished film. Seeking before opening the file makes
    /// this fast enough to do for every step of every language without anyone noticing.
    /// </summary>
    private async Task ExtractAsync(
        FilmPlan plan,
        string filmPath,
        string outputDirectory,
        string frames,
        CancellationToken cancellationToken)
    {
        var pictures = Pictures(plan, frames);

        EmptyFrameFolder(outputDirectory, frames);

        var last = await LastFrameMsAsync(filmPath, cancellationToken);

        foreach (var frame in plan.Frames)
        {
            var picture = pictures[frame.N];

            // Never past the last frame of picture. The video track of a finished film can end a frame
            // or two before its sound does, and a still picture of a short last step falls exactly in
            // that gap: ffmpeg then writes nothing at all and says nothing about it.
            var at = Math.Min(frame.AtMs, last);

            await Extract(["-y", "-ss", Seconds(at), "-i", filmPath, "-frames:v", "1"], outputDirectory, picture.Screen, cancellationToken);

            // The same moment of the same film, cropped. Rendering it separately would cost
            // a second seek and could land on a different frame; this cannot.
            if (frame.Control is { } box)
                await Extract(["-y", "-ss", Seconds(at), "-i", filmPath, "-frames:v", "1", "-vf", Crop(box)], outputDirectory, picture.Control!, cancellationToken);
        }
    }

    private async Task Extract(string[] arguments, string outputDirectory, string relative, CancellationToken cancellationToken)
    {
        var path = Local(outputDirectory, relative);

        await ExternalTool.RunAsync(command, [.. arguments, path], input: null, cancellationToken);

        if (!File.Exists(path))
            throw new RenderException(
                $"ffmpeg wrote no picture for '{relative}'. The moment asked for is probably past the end " +
                "of the film's picture — this is a bug in Cueline, please report it with the film.");
    }

    /// <summary>
    /// Where the last frame of picture starts, in milliseconds — measured from the video track, not
    /// from the file, whose length is the longer of picture and sound.
    /// </summary>
    private async Task<int> LastFrameMsAsync(string filmPath, CancellationToken cancellationToken)
        => await new FilmProbe(probe).VideoSecondsAsync(filmPath, cancellationToken) is { } seconds
            ? Math.Max(0, (int)Math.Floor(seconds * 1000) - LastFrameRoomMs)
            : int.MaxValue;

    /// <summary>A little more than one frame at thirty a second, so the seek lands on a frame that exists.</summary>
    private const int LastFrameRoomMs = 40;

    /// <summary>What each step's pictures are called, as the page refers to them.</summary>
    private static Dictionary<int, StepPictures> Pictures(FilmPlan plan, string frames)
        => plan.Frames.ToDictionary(
            frame => frame.N,
            frame => StepPictures.In(frames, frame.N, frame.Control is not null));

    private static string Local(string outputDirectory, string relative) => StillsFile.PathIn(outputDirectory, relative);

    /// <summary>
    /// The crop for one control, written against the picture's own size rather than in pixels.
    /// <para>
    /// The plan gives shares of the frame because it knows nothing about encoders; this is where
    /// they meet a real picture, and <c>iw</c> and <c>ih</c> mean it still works if the film was cut
    /// at a size nobody here was told about.
    /// </para>
    /// </summary>
    private static string Crop(ControlBox control)
        => $"crop=iw*{Share(control.Width)}:ih*{Share(control.Height)}:" +
            $"iw*{Share(control.X)}:ih*{Share(control.Y)}";

    /// <summary>
    /// Always with a dot. Read with a Polish or German locale a share would be written "0,25", and
    /// ffmpeg reads the comma as the end of one argument and the start of the next.
    /// </summary>
    private static string Share(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture);
}
