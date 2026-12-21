using System.Text;

namespace Cueline.Cli;

/// <summary>
/// Keeps the user's own folders out of what the tool shows on screen: <c>C:\Users\anna\AppData\Local\…</c>
/// is shown as <c>%LOCALAPPDATA%\…</c>, <c>C:\Users\anna\…</c> as <c>%USERPROFILE%\…</c>.
/// <para>
/// <b>Why.</b> A terminal running <c>cueline doctor</c> or <c>cueline install</c> is often the very thing
/// being filmed, and a published film should not carry the name of whoever recorded it. The variable
/// names still lead to the same folder: Explorer and <c>cmd</c> expand them as they are.
/// </para>
/// <para>
/// <b>Only on screen.</b> Output that goes into a pipe or a file — a script, <c>cueline mcp</c>, a log —
/// keeps the full paths, because a program reading them could not expand the variables.
/// </para>
/// </summary>
internal static class ProfilePaths
{
    /// <summary>
    /// The folders that give the user away, longest first so <c>%LOCALAPPDATA%</c> wins over
    /// <c>%USERPROFILE%</c>: both where the environment points and where Windows really keeps them,
    /// since a recording that moves the profile (a tutorial's own home folder) leaves the real one in
    /// the paths Windows itself hands out — <c>WindowsApps\wsb.exe</c>, for one.
    /// </summary>
    internal static IReadOnlyList<(string Folder, string Shown)> Folders(Func<string, string?> variable, Func<Environment.SpecialFolder, string> special)
    {
        var folders = new List<(string, string)>();

        void Add(string? folder, string shown)
        {
            // A drive letter counts on every system: a Windows profile printed by a run elsewhere, or
            // handed in by a test, is a whole path even where Path does not think so.
            if (string.IsNullOrWhiteSpace(folder) || !(Path.IsPathFullyQualified(folder) || IsDrivePath(folder)))
                return;

            folder = folder.TrimEnd('\\', '/');

            // A drive root is nobody's profile, and hiding it would hide every path.
            if (folder.Length <= 3)
                return;

            if (!folders.Any(f => string.Equals(f.Item1, folder, StringComparison.OrdinalIgnoreCase)))
                folders.Add((folder, shown));
        }

        Add(variable("LOCALAPPDATA"), "%LOCALAPPDATA%");
        Add(special(Environment.SpecialFolder.LocalApplicationData), "%LOCALAPPDATA%");
        Add(variable("APPDATA"), "%APPDATA%");
        Add(special(Environment.SpecialFolder.ApplicationData), "%APPDATA%");
        Add(variable("USERPROFILE"), "%USERPROFILE%");
        Add(special(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");

        return [.. folders.OrderByDescending(f => f.Item1.Length)];
    }

    /// <summary>The folders of the user running the tool.</summary>
    internal static IReadOnlyList<(string Folder, string Shown)> Current { get; } =
        OperatingSystem.IsWindows() ? Folders(Environment.GetEnvironmentVariable, Environment.GetFolderPath) : [];

    /// <summary>
    /// <paramref name="text"/> with every path inside one of <paramref name="folders"/> shown through
    /// its variable. Only a whole folder counts: <c>C:\Users\anna</c> is not hidden in <c>C:\Users\annabel</c>.
    /// </summary>
    internal static string Hide(string text, IReadOnlyList<(string Folder, string Shown)> folders)
    {
        if (string.IsNullOrEmpty(text) || folders.Count == 0)
            return text;

        foreach (var (folder, shown) in folders)
        {
            var at = 0;

            while ((at = text.IndexOf(folder, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                var end = at + folder.Length;

                if (end == text.Length || !IsNameCharacter(text[end]))
                {
                    text = string.Concat(text.AsSpan(0, at), shown, text.AsSpan(end));
                    at += shown.Length;
                }
                else
                {
                    at = end;
                }
            }
        }

        return text;
    }

    private static bool IsDrivePath(string folder)
        => folder.Length >= 3 && char.IsAsciiLetter(folder[0]) && folder[1] == ':' && folder[2] is '\\' or '/';

    private static bool IsNameCharacter(char c) => char.IsLetterOrDigit(c) || c is '.' or '-' or '_';

    /// <summary>
    /// Sends what the tool writes to the screen through <see cref="Hide"/>. Output redirected to a pipe
    /// or a file is left alone (see the class).
    /// </summary>
    internal static void HideOnScreen()
    {
        if (Current.Count == 0)
            return;

        if (!Console.IsOutputRedirected)
            Console.SetOut(new HidingWriter(Console.Out, Current));

        if (!Console.IsErrorRedirected)
            Console.SetError(new HidingWriter(Console.Error, Current));
    }

    /// <summary>
    /// A writer that hides the profile in every piece of text it passes on. Text is written in pieces,
    /// so a path cut in two between two writes would slip through: a line is held until it ends, and a
    /// piece without a line break is passed on at once only when it cannot be the start of a path.
    /// </summary>
    internal sealed class HidingWriter(TextWriter inner, IReadOnlyList<(string Folder, string Shown)> folders) : TextWriter
    {
        private readonly StringBuilder _pending = new();

        public override Encoding Encoding => inner.Encoding;

        public override IFormatProvider FormatProvider => inner.FormatProvider;

        public override string NewLine
        {
#pragma warning disable CS8765 // TextWriter.NewLine is declared [AllowNull] on the setter only.
            get => inner.NewLine;
            set => inner.NewLine = value;
#pragma warning restore CS8765
        }

        public override void Write(char value)
        {
            _pending.Append(value);

            if (value == '\n' || value == '\r' || !MayBeCut())
                Pass();
        }

        public override void Write(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            _pending.Append(value);

            if (value.Contains('\n', StringComparison.Ordinal) || value.Contains('\r', StringComparison.Ordinal) || !MayBeCut())
                Pass();
        }

        public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

        public override void WriteLine(string? value)
        {
            _pending.Append(value).Append(inner.NewLine);
            Pass();
        }

        public override void WriteLine()
        {
            _pending.Append(inner.NewLine);
            Pass();
        }

        public override void Flush()
        {
            Pass();
            inner.Flush();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Flush();

            base.Dispose(disposing);
        }

        /// <summary>Whether the text held so far ends with something that may grow into a profile path.</summary>
        private bool MayBeCut()
        {
            var tail = _pending.ToString();
            var start = tail.LastIndexOfAny([' ', '\t', '"', '\'', '(', '[']) + 1;
            var word = tail[start..];

            return word.Length > 0 && folders.Any(f => f.Folder.StartsWith(word, StringComparison.OrdinalIgnoreCase) || word.StartsWith(f.Folder, StringComparison.OrdinalIgnoreCase));
        }

        private void Pass()
        {
            if (_pending.Length == 0)
                return;

            inner.Write(Hide(_pending.ToString(), folders));
            _pending.Clear();
        }
    }
}
