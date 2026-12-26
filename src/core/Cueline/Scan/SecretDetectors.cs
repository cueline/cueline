using System.Text.RegularExpressions;

namespace Cueline.Render.Scan;

/// <summary>
/// Looks through text read off a film's frames for what should not be in a published film: e-mail
/// addresses, tokens and keys, passwords, card and bank account numbers, Polish PESEL and NIP numbers,
/// and the account name in a path into someone's own folder (<c>C:\Users\anna\…</c>, <c>/home/anna/…</c>).
/// <para>
/// <b>Numbers are checked, not just matched.</b> Sixteen digits are a card number only when the Luhn
/// check passes, an IBAN only when its mod-97 check does, a PESEL or a NIP only when its check digit
/// is right. Without that, every order number and timestamp in a film would be reported, and a report
/// full of noise is one nobody reads.
/// </para>
/// <para>
/// <b>Read text is not typed text.</b> OCR splits and joins words in its own way, so the patterns
/// allow the spaces and dashes a person or the OCR puts into long numbers, and a token is looked for
/// within a line, not as a whole line.
/// </para>
/// </summary>
internal static partial class SecretDetectors
{
    /// <summary>Kinds, as the report names them.</summary>
    public const string Email = "e-mail address", Jwt = "JWT token", Bearer = "bearer token",
        AwsKey = "AWS access key", GitHubToken = "GitHub token", GoogleKey = "Google API key",
        AzureKey = "Azure key", AzureSecret = "Azure client secret", SlackToken = "Slack token",
        PrivateKey = "private key", ApiKey = "API key", Password = "password", HighEntropy = "random-looking string",
        Card = "card number", Iban = "IBAN", Pesel = "PESEL", Nip = "NIP", UserFolder = "user folder";

    /// <summary>
    /// Folders under <c>Users</c> or <c>home</c> that belong to no one in particular: a path into one of
    /// them names no person. Placeholders (<c>%USERNAME%</c>, <c>&lt;you&gt;</c>, <c>$USER</c>) never match.
    /// </summary>
    private static readonly string[] SharedProfiles =
        ["Public", "Default", "Default User", "All Users", "runner", "runneradmin", "vscode", "node", "root"];

    /// <summary>
    /// Addresses at domains reserved for examples (RFC 2606 and RFC 6761): nobody receives mail there,
    /// so a film showing one shows nobody's address.
    /// </summary>
    private static readonly string[] ReservedDomains = ["example.com", "example.org", "example.net"];

    private static readonly string[] ReservedSuffixes = [".example", ".test", ".invalid", ".localhost"];

    /// <summary>
    /// Everything in <paramref name="line"/> that looks like a secret, the most specific kind first —
    /// read as it is, and once more with the letters OCR confuses in capitals set right.
    /// </summary>
    public static IReadOnlyList<SecretMatch> Find(string line)
    {
        ArgumentNullException.ThrowIfNull(line);

        var found = FindIn(line).ToList();
        var corrected = Unconfuse(line);

        if (corrected != line)
            found.AddRange(FindIn(corrected).Where(m => !found.Any(f => f.Kind == m.Kind && f.Value == m.Value)));

        return found;
    }

    /// <summary>
    /// The line with OCR's usual misreading undone in runs of capitals and digits: a lower-case
    /// <c>l</c> where an <c>I</c> was, a lower-case <c>o</c> where an <c>O</c> was. Keys are written in
    /// capitals and digits, and Windows' OCR reads <c>AKIAIOSF...</c> as <c>AKIAlOSF...</c> — which no
    /// key pattern matches. Only a long run that is otherwise all capitals and digits is touched.
    /// </summary>
    public static string Unconfuse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);

        return KeyLikeRun().Replace(line, m =>
        {
            var run = m.Value;
            var lower = run.Count(char.IsAsciiLetterLower);

            return lower is > 0 and <= 3 && run.Where(char.IsAsciiLetterLower).All(c => c is 'l' or 'o')
                ? run.Replace('l', 'I').Replace('o', 'O')
                : run;
        });
    }

    /// <summary>
    /// Keys and tokens with a shape of their own, the most specific first, each with the part of the match
    /// that is the secret (<see langword="null"/>: all of it).
    /// </summary>
    private static readonly (string Kind, Func<Regex> Pattern, string? Group)[] Keys =
    [
        (PrivateKey, PrivateKeyPattern, null),
        (ApiKey, SkKeyPattern, null),
        (ApiKey, LabelledHexPattern, "value"),
        (Jwt, JwtPattern, null),
        (Bearer, BearerPattern, "token"),
        (AwsKey, AwsPattern, null),
        (GitHubToken, GitHubPattern, null),
        (GoogleKey, GooglePattern, null),
        (SlackToken, SlackPattern, null),
        (AzureSecret, AzureSecretPattern, null),
        (AzureKey, AzureConnectionPattern, "key"),
        (AzureKey, AzureAccountKeyPattern, null),
    ];

    private static List<SecretMatch> FindIn(string line)
    {
        var found = new SecretFindings();

        foreach (var (kind, pattern, group) in Keys)
        {
            foreach (Match m in pattern().Matches(line))
                found.Add(kind, group is null ? m.Groups[0] : m.Groups[group]);
        }

        FindPersonal(line, found);
        FindAccounts(line, found);
        FindNumbers(line, found);

        foreach (Match m in TokenPattern().Matches(line))
        {
            if (LooksRandom(m.Value))
                found.Add(HighEntropy, m);
        }

        return found.All;
    }

    /// <summary>What names a person: the account in a profile path, an e-mail address, a password.</summary>
    private static void FindPersonal(string line, SecretFindings found)
    {
        // The account name in a path into someone's profile: what tells who recorded the film.
        foreach (Match m in UserFolderPattern().Matches(line))
        {
            if (!SharedProfiles.Contains(m.Groups["name"].Value, StringComparer.OrdinalIgnoreCase))
                found.Add(UserFolder, m.Groups["name"]);
        }

        foreach (Match m in AssignedPattern().Matches(line))
        {
            if (IsAssignedSecret(m.Groups["value"].Value))
                found.Add(ApiKey, m.Groups["value"]);
        }

        foreach (Match m in LabelledPattern().Matches(line))
        {
            if (IsShownPassword(m))
                found.Add(Password, m.Groups["value"]);
        }

        // After the labelled values: a password with an @ in it is a password, whole, not an address.
        foreach (Match m in EmailPattern().Matches(line))
        {
            if (!IsReserved(m.Groups["domain"].Value))
                found.Add(Email, m);
        }
    }

    /// <summary>A value written into a variable, not a placeholder (<c>$VAR</c>, <c>%VAR%</c>, <c>&lt;key&gt;</c>) or a word.</summary>
    private static bool IsAssignedSecret(string value)
        => !IsHidden(value) && value[0] is not ('$' or '%' or '{' or '<')
            && (value.Any(char.IsAsciiDigit) || HasMixedCase(value));

    /// <summary>What a secret is replaced with in text that leaves the machine or lands in a report.</summary>
    public const string Hidden = "[hidden]";

    /// <summary>
    /// <paramref name="text"/> with everything that looks like a secret replaced by <see cref="Hidden"/>:
    /// for exception messages and test output, which are typed text, so OCR's corrections are not applied.
    /// A long random-looking run that is a path or a name with underscores is left as it is — hidden, it
    /// would take from a stack trace what says where to look.
    /// </summary>
    public static string Hide(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // What a test typed into a field is hidden first, whatever it looks like: a password typed by
        // fill("…") has no label in Playwright's call log.
        var typed = TypedValuePattern().Replace(PrivateKeyBlock().Replace(text, Hidden), "${head}" + Hidden + "${close}");
        var lines = typed.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            // Labelled values first and whole, so that no other pattern leaves a part of one behind.
            foreach (var value in LabelledPattern().Matches(lines[i]).Where(IsShownPassword).Select(m => m.Groups["value"]).Reverse().ToList())
                lines[i] = string.Concat(lines[i].AsSpan(0, value.Index), Hidden, lines[i].AsSpan(value.Index + value.Length));

            foreach (var match in FindIn(lines[i]).OrderByDescending(m => m.Value.Length))
            {
                if (match.Kind != HighEntropy || (match.Value.Count(c => c == '/') < 2 && match.Value.Count(c => c == '_') < 2))
                    lines[i] = lines[i].Replace(match.Value, Hidden, StringComparison.Ordinal);
            }
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Whether a labelled value is a password shown in the open. A field that shows dots or stars is a
    /// field that hides what is in it — the point. And "Token: Generate" is a button, not a token: after
    /// the looser labels, only a value with a digit or both cases in it counts — unless it is in quotes or
    /// after "Bearer" or "Basic".
    /// </summary>
    private static bool IsShownPassword(Match match)
    {
        var label = match.Groups["label"].Value;
        var value = match.Groups["value"].Value;

        if (IsHidden(value) || PlaceholderPattern().IsMatch(value))
            return false;

        var loose = !match.Groups["quote"].Success && !match.Groups["scheme"].Success
            && (label.EndsWith("secret", StringComparison.OrdinalIgnoreCase)
                || label.EndsWith("token", StringComparison.OrdinalIgnoreCase)
                || label.Equals("authorization", StringComparison.OrdinalIgnoreCase)
                || label.StartsWith("api", StringComparison.OrdinalIgnoreCase));

        return !loose || value.Any(char.IsAsciiDigit) || HasMixedCase(value);
    }

    private static bool HasMixedCase(string value)
        => value.Any(char.IsUpper) && value.Skip(1).Any(char.IsUpper) && value.Any(char.IsLower);

    /// <summary>Bank accounts: an IBAN, and a Polish account number written without its "PL".</summary>
    private static void FindAccounts(string line, SecretFindings found)
    {
        foreach (Match m in IbanPattern().Matches(line))
        {
            // The pattern is greedy and takes a word after the number with it — "... 2874 PLN" — so a
            // failed check is tried again without the trailing words.
            var candidate = m.Value;

            while (!IsIban(candidate) && candidate.LastIndexOf(' ') is > 4 and var cut)
                candidate = candidate[..cut];

            if (IsIban(candidate))
                found.AddAt(Iban, m.Index, candidate);
        }

        // 26 digits, checked as the IBAN they are.
        foreach (Match m in AccountPattern().Matches(line))
        {
            if (IsIban("PL" + Digits(m.Value)))
                found.Add(Iban, m);
        }
    }

    /// <summary>Numbers with a check digit: cards, PESEL and NIP.</summary>
    private static void FindNumbers(string line, SecretFindings found)
    {
        foreach (Match m in CardPattern().Matches(line))
        {
            if (IsCard(m.Value))
                found.Add(Card, m);
        }

        foreach (Match m in PeselPattern().Matches(line))
        {
            if (IsPesel(m.Value))
                found.Add(Pesel, m);
        }

        // Ten bare digits pass the NIP check one time in eleven — timestamps, phone numbers — so a NIP
        // without its dashes counts only with "NIP" on the same line.
        var labelled = NipLabel().IsMatch(line);

        foreach (Match m in NipPattern().Matches(line))
        {
            if (IsNip(m.Value) && (labelled || m.Value.Contains('-', StringComparison.Ordinal)))
                found.Add(Nip, m);
        }
    }

    /// <summary>
    /// A value as it may be printed, with its length: the first and last two characters of a long one
    /// (sixteen or more), only the last two of a shorter one (eight or more), and nothing of a short one
    /// — four characters of a seven-character password would be most of it. A PESEL or a NIP shows
    /// nothing either: its first digits are a date of birth.
    /// </summary>
    public static string Mask(string value, string? kind = null)
    {
        ArgumentNullException.ThrowIfNull(value);

        var length = $"({value.Length} chars)";

        if (kind is Pesel or Nip || value.Length < 8)
            return $"{new string('•', Math.Min(value.Length, 8))} {length}";

        return value.Length < 16
            ? $"…{value[^2..]} {length}"
            : $"{value[..2]}…{value[^2..]} {length}";
    }

    /// <summary>
    /// Whether a long run of letters and digits looks random rather than like words: letters of both
    /// cases and digits all in it, and little repetition — at least four bits of entropy per character.
    /// </summary>
    public static bool LooksRandom(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        if (token.Length < 24 || !token.Any(char.IsAsciiDigit) || !token.Any(char.IsAsciiLetterUpper) || !token.Any(char.IsAsciiLetterLower))
            return false;

        return Entropy(token) >= 4.0;
    }

    /// <summary>Shannon entropy, in bits per character.</summary>
    public static double Entropy(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.GroupBy(c => c)
            .Select(g => (double)g.Count() / text.Length)
            .Sum(p => -p * Math.Log2(p));
    }

    /// <summary>
    /// Whether an address is nobody's: at a domain reserved for examples — or not an address at all,
    /// but a file name OCR read an <c>e</c> of as <c>@</c>: <c>st@p-01.png</c> ends in a file type,
    /// not in a domain anybody gets mail at. An ending that is also a top-level domain (<c>.md</c>,
    /// <c>.zip</c>) is not a file type here.
    /// </summary>
    private static bool IsReserved(string domain)
    {
        var lower = domain.ToLowerInvariant();

        return ReservedDomains.Any(d => lower == d || lower.EndsWith("." + d, StringComparison.Ordinal))
            || ReservedSuffixes.Any(s => lower.EndsWith(s, StringComparison.Ordinal))
            || FileTypes.Contains(lower[(lower.LastIndexOf('.') + 1)..]);
    }

    private static readonly HashSet<string> FileTypes = new(StringComparer.Ordinal)
    {
        "png", "jpg", "jpeg", "gif", "svg", "webp", "webm", "mp4", "mp3", "wav", "vtt", "json", "xml", "yml",
        "yaml", "txt", "htm", "html", "css", "js", "ts", "cs", "csproj", "dll", "exe", "pdf", "ps1",
    };

    /// <summary>
    /// Whether a value is a masked field: dots, stars or circles — or one character repeated, which is
    /// how OCR reads a row of dots it does not recognise (<c>eeeeeee</c>, <c>........</c>, <c>°°°°</c>).
    /// </summary>
    private static bool IsHidden(string value)
        => value.All(c => c is '•' or '●' or '*' or '·' or '∙' or '○' or '.' or '°' or '…')
            || (value.Length >= 4 && value.Distinct().Count() == 1);

    private static string Digits(string text) => new([.. text.Where(char.IsAsciiDigit)]);

    // Windows: a drive, then Users. Windows' OCR reads a terminal's C:\Users\anna\AppData as
    // "C : \Users \anna \AppData" and now and then a backslash as a bar or a slash, so spaces and all
    // three separators are allowed. Linux and macOS: /home or /Users at the very start of a path, so a
    // folder that happens to be called "home" deeper down (C:\Tutorial\home\piper) is not taken for one.
}
