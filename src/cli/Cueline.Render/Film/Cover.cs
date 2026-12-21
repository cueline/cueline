using Cueline.Artifacts;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// Gives a finished film the picture it shows when it is not playing: one frame of the film, written
/// out as a PNG beside it and embedded in the file as its cover.
/// <para>
/// Without one, Windows Explorer and most players make up their own thumbnail from a frame somewhere
/// in the middle — usually a half-finished moment that says nothing about what the film is.
/// </para>
/// <para>
/// Embedded by copying, never by encoding. The picture and sound are the same bytes afterwards, so
/// this can be done to a film nobody can record again, and done twice.
/// </para>
/// </summary>
internal sealed class Cover(string command = FfmpegCommands.Ffmpeg)
{
    /// <summary>Where a film's picture goes: <c>&lt;name&gt;.poster.png</c> beside it.</summary>
    public static string PathFor(string film)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(film);

        return new FilmFile(Path.GetDirectoryName(Path.GetFullPath(film))!, Path.GetFileNameWithoutExtension(film)).Beside(FilmFile.Poster);
    }

    /// <summary>
    /// Refuses a moment the film does not have.
    /// <para>
    /// Asked before the cut, when the length is already known and a mistyped number costs nothing. A
    /// frame just past the end would otherwise be noticed only by the encoder, after the whole film.
    /// </para>
    /// </summary>
    public static void Check(double seconds, int filmMs)
    {
        if (seconds < 0 || seconds * 1000 >= filmMs)
            throw new RenderException(
                $"\"look.poster.at\" asks for the frame at {Number(seconds)} s of a film " +
                $"{Number(filmMs / 1000.0)} s long. Change it in the project configuration and run " +
                "'cueline cut' again: the recording is still there.");
    }

    /// <summary>
    /// What takes the frame. The film's own picture: a cover from an earlier run is never the source.
    /// The codec is named because ffmpeg otherwise goes by the extension, and a temporary name has
    /// none it knows: it writes a JPEG and the file called <c>poster.png</c> is not a PNG.
    /// </summary>
    public static IReadOnlyList<string> FrameArguments(string film, double seconds, string picture) =>
    [
        "-v", "error",
        "-y",
        "-ss", Number(seconds),
        "-i", film,
        "-map", "0:V:0",
        "-frames:v", "1",
        "-update", "1",
        "-f", "image2",
        "-c:v", "png",
        picture,
    ];

    /// <summary>A black picture the size of <paramref name="frame"/>: the cover the file itself carries.</summary>
    public static IReadOnlyList<string> BlackArguments(string frame, string picture) =>
    [
        "-v", "error",
        "-y",
        "-i", frame,
        "-vf", "drawbox=t=fill:c=black",
        "-frames:v", "1",
        "-update", "1",
        "-f", "image2",
        "-c:v", "png",
        picture,
    ];

    /// <summary>
    /// What writes the film again with its cover.
    /// <para>
    /// <c>0:V</c> rather than <c>0:v</c> is what makes it repeatable: it leaves out a cover the film
    /// already has, so a second run replaces the first instead of adding to it. Nothing maps the data
    /// stream either: that is the text track the muxer makes out of the chapters, and it makes a new
    /// one from <c>-map_chapters</c>.
    /// </para>
    /// <para>
    /// The MP4 muxer writes a stream marked <c>attached_pic</c> as the <c>covr</c> tag, which is the
    /// place Windows looks. The PNG goes in as it is, so the cover is the same bytes as the file
    /// beside the film.
    /// </para>
    /// </summary>
    public static IReadOnlyList<string> EmbedArguments(string film, string picture, string output) =>
    [
        "-v", "error",
        "-y",
        "-i", film,
        "-i", picture,
        "-map", "0:V:0",
        "-map", "0:a?",
        "-map", "0:s?",
        "-map", "1:0",
        "-map_metadata", "0",
        "-map_chapters", "0",
        "-c", "copy",
        "-disposition:v:1", "attached_pic",
        "-movflags", "+faststart",
        "-f", "mp4",
        output,
    ];

    /// <summary>
    /// Takes the frame at a moment of the film, writes it beside the film and embeds it.
    /// <para>
    /// Everything is made under a temporary name and moved into place last, so a failure at any point
    /// leaves the film, and any picture it already had, as they were.
    /// </para>
    /// </summary>
    /// <returns>Where the picture landed.</returns>
    public async Task<string> MakeAsync(string film, double seconds, CancellationToken cancellationToken = default)
    {
        var path = Path.GetFullPath(film);

        if (!File.Exists(path))
            throw new RenderException($"There is no film at '{path}'.");

        var picture = PathFor(path);
        var frame = $"{picture}.tmp";
        var written = $"{path}.poster.tmp";
        var black = $"{picture}.black.tmp";

        try
        {
            await ExternalTool.RunAsync(command, FrameArguments(path, seconds, frame), input: null, cancellationToken);

            // Past the end ffmpeg has nothing to write, and whether it calls that an error depends on
            // the version.
            if (!File.Exists(frame))
                throw new RenderException($"'{path}' has no frame at {Number(seconds)} s. Is it shorter than that?");

            // The file's own cover is black, at the film's size: a player shows it, at whatever
            // resolution it has so far, while the film loads, and a frame of the film shown that way
            // looked pixelated and frozen. The chosen frame stays beside the film,
            // where an index or a page shows it at full size.
            await ExternalTool.RunAsync(command, BlackArguments(frame, black), input: null, cancellationToken);
            await ExternalTool.RunAsync(command, EmbedArguments(path, black, written), input: null, cancellationToken);

            Replace(written, path);
            File.Move(frame, picture, overwrite: true);
        }
        finally
        {
            File.Delete(frame);
            File.Delete(black);
            File.Delete(written);
        }

        return picture;
    }

    private static void Replace(string written, string film)
    {
        try
        {
            File.Move(written, film, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new RenderException($"'{film}' could not be replaced: is it open in a player? ({ex.Message})", ex);
        }
    }
}
