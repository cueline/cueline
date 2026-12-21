namespace Cueline.Render;

/// <summary>Text files written beside a film: subtitles, chapters, the description, the guide.</summary>
internal static class TextFile
{
    /// <summary>Writes <paramref name="text"/> as UTF-8 without a byte order mark, making the folder, and returns the path.</summary>
    public static string Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, text);

        return path;
    }
}
