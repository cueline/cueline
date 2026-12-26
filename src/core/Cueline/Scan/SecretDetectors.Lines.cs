namespace Cueline.Render.Scan;

internal static partial class SecretDetectors
{
    /// <summary>
    /// Hides secrets in text that arrives one line at a time — a test run's output as it comes.
    /// <see cref="Hide(string)"/> given one line sees one line, so a private key, which spans many, would
    /// keep its middle lines whole: this remembers an open <c>-----BEGIN … PRIVATE KEY-----</c> and leaves
    /// out every line up to its <c>-----END … PRIVATE KEY-----</c>, so the whole key becomes one
    /// <see cref="Hidden"/>, as it does in text hidden all at once.
    /// <para>
    /// One per stream. Two streams through one are safe, but while a key in one of them is open the other's
    /// lines are left out too: fewer lines shown, never a secret.
    /// </para>
    /// </summary>
    public sealed class LineByLine
    {
        private readonly Lock _gate = new();
        private bool _inKey;

        /// <summary>The next line as it may be shown, or <see langword="null"/> for a line inside a private key.</summary>
        /// <param name="line">The line, without its line break.</param>
        public string? Next(string line)
        {
            ArgumentNullException.ThrowIfNull(line);

            lock (_gate)
            {
                if (_inKey)
                {
                    var end = PrivateKeyEnd().Match(line);

                    if (!end.Success)
                        return null;

                    // What follows the key on its last line is shown, hidden as any other line is.
                    _inKey = false;
                    var after = line[(end.Index + end.Length)..];

                    return string.IsNullOrWhiteSpace(after) ? null : Open(after);
                }

                return Open(line);
            }
        }

        /// <summary>A line outside a key: hidden as it is, or cut where a key starts that does not end on it.</summary>
        private string Open(string line)
        {
            var begin = PrivateKeyPattern().Match(line);

            if (!begin.Success)
                return Hide(line);

            // A key that ends on this line is hidden whole; another may start after it.
            var end = PrivateKeyEnd().Match(line, begin.Index + begin.Length);

            if (end.Success)
            {
                var cut = end.Index + end.Length;

                return Hide(line[..cut]) + Open(line[cut..]);
            }

            _inKey = true;

            return Hide(line[..begin.Index]) + Hidden;
        }
    }
}
