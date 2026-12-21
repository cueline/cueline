using System.Text;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// The lines added to a log since it was last read — complete lines only, so a line the Sandbox is
/// still writing is passed on whole, the next time.
/// </summary>
internal sealed class LogTail(string path)
{
    private readonly Decoder _decoder = new UTF8Encoding(false).GetDecoder();
    private readonly StringBuilder _pending = new();
    private long _position;

    /// <summary>The complete lines written since the last call.</summary>
    public IReadOnlyList<string> Read()
    {
        if (!File.Exists(path))
            return [];

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

            stream.Position = _position;

            var buffer = new byte[8192];
            var chars = new char[new UTF8Encoding(false).GetMaxCharCount(buffer.Length)];
            int read;

            // Bytes, counted as they are read: whatever is appended meanwhile is read next time, and a
            // letter split between two reads is finished by the decoder, which keeps its first half.
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                _position += read;
                _pending.Append(chars, 0, _decoder.GetChars(buffer, 0, read, chars, 0));
            }
        }
        catch (IOException)
        {
            // The Sandbox is writing it this very moment: the lines are read next time.
            return [];
        }

        var text = _pending.ToString();
        var end = text.LastIndexOf('\n');

        if (end < 0)
            return [];

        _pending.Clear().Append(text[(end + 1)..]);

        return [.. text[..end].Split('\n').Select(l => l.TrimEnd('\r').TrimStart('\uFEFF'))];
    }
}
