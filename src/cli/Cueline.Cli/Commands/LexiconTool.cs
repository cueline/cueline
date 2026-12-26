using System.Text.RegularExpressions;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Cli.Commands;

/// <summary>
/// The lexicon, from the command line: what the narrator is sent for a sentence
/// (<c>cueline lexicon show</c>), which words in the stories will likely sound wrong
/// (<c>cueline lexicon check</c>), and the lexicon as a PLS file for a service's own dictionary
/// (<c>cueline lexicon pls</c>). Nothing is said and nothing is paid for.
/// </summary>
internal static partial class LexiconTool
{
    /// <summary>
    /// Runs one of the three, for the project found from the current folder — <c>check</c> without an
    /// assembly asking the tests of a project played through <c>"test.command"</c> for the cues.
    /// </summary>
    public static async Task<int> RunAsync(string[] options, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);

        var from = Directory.GetCurrentDirectory();
        var root = ProjectRoot.Find(from);

        if (options is not ["check", .. var rest]
            || Arguments.Positional(rest) is { } first && Arguments.IsAssembly(first)
            || root is null
            || string.IsNullOrWhiteSpace(ProjectConfig.Load(root).Test.Command))
        {
            return Run(options, output);
        }

        var workspace = Workspace.ForProject(root);
        var (_, described) = await ContractRunner.DescribeAsync(workspace, Arguments.Positional(rest), Console.Error);

        return Check(workspace.Config.ForRendering(workspace.Root), described.SelectMany(Cues), output);
    }

    /// <summary>Runs one of the three, for the project found from the current folder.</summary>
    public static int Run(string[] options, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);

        var from = Directory.GetCurrentDirectory();
        var root = ProjectRoot.Find(from) ?? from;
        var project = ProjectConfig.Load(root);
        var render = project.ForRendering(root);

        switch (options)
        {
            case ["show", .. var rest]:
                return ShowOptions(rest, render, project, root, output);

            case ["check", var assembly, .. var rest]:
                return CheckAssembly(assembly, Arguments.Positional(rest), render, output);

            case ["pls", .. var rest]:
                return PlsOptions(rest, render, from, output);

            default:
                output.WriteLine(
                    """
                    cueline lexicon show "<sentence>" [--lang l] [--engine e --voice v]
                    cueline lexicon check <assembly> [slug]
                    cueline lexicon check [slug]          (a project played through "test.command")
                    cueline lexicon pls --lang <code> [--out file.pls]
                    """);

                return 1;
        }
    }

    /// <summary><c>show</c> with the arguments after it.</summary>
    private static int ShowOptions(string[] rest, RenderConfig render, ProjectConfig project, string root, TextWriter output)
    {
        var text = Arguments.Positional(rest, "--lang", "--engine", "--voice")
            ?? throw new RenderException("cueline lexicon show \"<sentence>\" — the sentence to show is missing.");

        return Show(
            render, text, Arguments.Language(rest, "--lang"), Arguments.Option(rest, "--engine"), Arguments.Option(rest, "--voice"), output,
            LexiconFiles.Origins(project, root));
    }

    /// <summary><c>check</c> of the stories in an assembly: all of them, or the one with <paramref name="slug"/>.</summary>
    private static int CheckAssembly(string assembly, string? slug, RenderConfig render, TextWriter output)
    {
        var workspace = Workspace.For(assembly);
        var stories = slug is null
            ? workspace.Assembly.Stories().Values.Select(s => s.Story)
            : [workspace.Story(slug).Story];

        return Check(render, stories.SelectMany(Cues), output);
    }

    /// <summary><c>pls</c> with the arguments after it: printed, or written to <c>--out</c> (relative to <paramref name="from"/>).</summary>
    private static int PlsOptions(string[] rest, RenderConfig render, string from, TextWriter output)
    {
        var language = Arguments.Language(rest, "--lang") ?? (render.Languages is [var first, ..] ? first : Language.English);
        var pls = Pls(render.Lexicon, language, out var skipped);

        if (Arguments.Option(rest, "--out") is { } file)
        {
            File.WriteAllText(Path.GetFullPath(file, from), pls);
            output.WriteLine($"pls        {Path.GetFullPath(file, from)}");
        }
        else
        {
            output.WriteLine(pls);
        }

        foreach (var line in skipped)
            Console.Error.WriteLine($"pls        {line}");

        return 0;
    }

    /// <summary>
    /// Prints what a voice's engine is sent for <paramref name="text"/>: the SSML or the text, what
    /// the speech cache keys it by, the lexicon headwords the sentence contains with the file each comes
    /// from (<paramref name="origins"/>, from <see cref="LexiconFiles.Origins"/>), and anything that could
    /// not be said the way it was asked.
    /// </summary>
    public static int Show(
        RenderConfig render, string text, Language? language, string? engine, string? voice, TextWriter output,
        IReadOnlyDictionary<(string Language, string Word), string>? origins = null)
    {
        ArgumentNullException.ThrowIfNull(render);
        ArgumentNullException.ThrowIfNull(output);

        var lang = language ?? (render.Languages is [var first, ..] ? first : Language.English);
        var choice = Voices.Choice(render, lang, engine, voice, rate: null);
        var warnings = new List<string>();
        var (line, spoken, made) = Speaking.Prepare(render, text, lang, choice, CloudEngines.For(render), warnings);

        output.WriteLine($"engine     {spoken.Engine} · {spoken.Voice} · {lang}");
        output.WriteLine($"screen     {new Pronunciation(render.Pronounce).Write(text)}");
        output.WriteLine($"sent       {made.Preview(line, spoken, lang)}");
        try
        {
            var cacheVoice = made.CacheVoiceAsync(spoken, CancellationToken.None).AsTask().GetAwaiter().GetResult();

            output.WriteLine($"cache key  {SpeechKey.For(line.Canonical, spoken.Engine, cacheVoice, lang)}");
        }
        catch (RenderException ex)
        {
            // Cueline Voice says a voice's revision only while it runs.
            output.WriteLine($"cache key  not known: {ex.Message}");
        }


        // Each headword the render finds in the sentence, with the file it comes from, so a word said wrongly
        // is fixed where it is written. The render's own reading decides: tokens expanded, brackets taken out,
        // a spelled word not named for the same letters in small type, and "pl-PL" named by the "pl" words it
        // reads when it has none of its own. Longest first, as it matches.
        var headwords = Terms(Speaking.Read(render, text, lang).Parts).Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
        var words = render.Lexicon.WordsOf(lang);
        var found = (origins ?? new Dictionary<(string Language, string Word), string>())
            .Where(o => o.Key.Language == words && headwords.Contains(o.Key.Word))
            .OrderByDescending(o => o.Key.Word.Length)
            .ThenBy(o => o.Key.Word, StringComparer.Ordinal);

        foreach (var origin in found)
            output.WriteLine($"lexicon    {origin.Key.Word} · {origin.Value}");

        foreach (var warning in warnings.Distinct(StringComparer.Ordinal))
            output.WriteLine($"warning    {warning}");

        return 0;
    }

    /// <summary>The lexicon words of a paragraph, those inside a stressed part too.</summary>
    private static IEnumerable<TermPart> Terms(IEnumerable<UtterancePart> parts)
        => parts.SelectMany(p => p switch
        {
            TermPart term => Enumerable.Repeat(term, 1),
            EmphasisPart emphasis => Terms(emphasis.Inner),
            _ => Enumerable.Empty<TermPart>(),
        });

    /// <summary>
    /// Lists the words in <paramref name="cues"/> that are likely to sound wrong and that neither the
    /// lexicon nor a pronunciation token covers: words in capitals (an acronym is read as a word or
    /// spelled, and either may be wrong), words with digits inside, and words with a capital in the
    /// middle (product names). Each with how often and where it appears, most frequent first.
    /// </summary>
    public static int Check(RenderConfig render, IEnumerable<(string Story, string Language, string Cue)> cues, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(render);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(output);

        var found = new Dictionary<(string Language, string Word), (int Count, SortedSet<string> Stories)>();
        var warnings = new List<string>();
        var pronunciation = new Pronunciation(render.Pronounce);

        foreach (var (story, written, cue) in cues)
        {
            // A story's languages were checked when it was read, and a steps.json was written from one.
            var language = Language.Parse(written);
            string expanded;

            try
            {
                expanded = pronunciation.Expand(cue, language);
            }
            catch (RenderException ex)
            {
                warnings.Add($"{story} ({language}): {ex.Message}");
                continue;
            }

            Utterance utterance;

            try
            {
                utterance = Directives.Read(expanded, language, render.Lexicon, warnings);
            }
            catch (RenderException ex)
            {
                warnings.Add($"{story} ({language}): {ex.Message}");
                continue;
            }

            foreach (var part in utterance.Parts.OfType<PlainPart>())
            {
                foreach (Match word in Word().Matches(part.Text))
                {
                    if (!Suspicious(word.Value))
                        continue;

                    var at = (language, word.Value);
                    var (count, stories) = found.TryGetValue(at, out var known) ? known : (0, new SortedSet<string>(StringComparer.Ordinal));

                    stories.Add(story);
                    found[at] = (count + 1, stories);
                }
            }
        }

        if (found.Count == 0)
            output.WriteLine("lexicon    nothing likely to sound wrong was found.");

        foreach (var ((language, word), (count, stories)) in found
            .OrderByDescending(f => f.Value.Count)
            .ThenBy(f => f.Key.Language, StringComparer.Ordinal)
            .ThenBy(f => f.Key.Word, StringComparer.Ordinal))
        {
            output.WriteLine($"{language,-4} {word,-24} {count,4}×  {string.Join(", ", stories)}");
        }

        foreach (var warning in warnings.Distinct(StringComparer.Ordinal))
            output.WriteLine($"warning    {warning}");

        if (found.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Add the ones that sound wrong to \"lexicon\" in cueline.json, for example:");
            output.WriteLine("  \"lexicon\": { \"pl\": { \"MEPS\": \"Meps\", \"NIP\": { \"spell\": true } } }");
            output.WriteLine("and hear one with: cueline voices --sample <lang> --text \"...\"");
        }

        return 0;
    }

    /// <summary>
    /// The lexicon of one language as a W3C Pronunciation Lexicon (PLS 1.0) — what Azure reads from a
    /// public address through SSML's <c>lexicon</c> element, and what ElevenLabs takes as a
    /// pronunciation dictionary. A word or form with <c>say</c> is an alias; one with
    /// <c>ipa</c> alone a phoneme; a spelled word an alias of its letters —
    /// <see cref="TermPart.Letters"/>, the ones the render says, spaced apart.
    /// <para>
    /// A PLS file matches whole words only, so inflected forms are not in it unless <c>forms</c> lists
    /// them, and a foreign phrase (<c>lang</c>) has no place in it. That is why films do not use it:
    /// Cueline replaces the words itself, endings included. This is for other tools that read PLS.
    /// </para>
    /// <para>
    /// A PLS file also matches in one case, so a word found in any case is a lexeme with a grapheme for each
    /// of <see cref="Lexicon.Spellings"/> — as written first, then in small letters, with a capital first and
    /// in capitals. A spelling another word writes exactly is left to that word, and none appears twice.
    /// </para>
    /// </summary>
    public static string Pls(Lexicon lexicon, Language language, out IReadOnlyList<string> skipped)
    {
        ArgumentNullException.ThrowIfNull(lexicon);

        XNamespace ns = "http://www.w3.org/2005/01/pronunciation-lexicon";
        var lexemes = new List<XElement>();
        var left = new List<string>();
        var entries = lexicon.Entries(language);

        // Every word as written is its own; a case variant goes to the first word that needs it.
        var taken = new HashSet<string>(
            entries.SelectMany(e => (e.Value.Forms ?? []).Keys.Prepend(e.Key)), StringComparer.Ordinal);

        foreach (var (written, entry) in entries)
        {
            if (entry.Spell)
                lexemes.Add(Lexeme(ns, [written], new XElement(ns + "alias", string.Join(" ", TermPart.Letters(written)))));
            else if (Sound(ns, entry) is { } said)
                lexemes.Add(Lexeme(ns, Graphemes(written, entry, taken), said));
            else if (entry.Lang is not null)
                left.Add($"'{written}' is read in {entry.Lang}, which a PLS file cannot say; it is left out.");

            // A form is a headword of its own: its say is an alias, its ipa alone a phoneme.
            foreach (var (form, formed) in entry.Forms ?? [])
                if (Sound(ns, formed.ToEntry(entry)) is { } formSaid)
                    lexemes.Add(Lexeme(ns, Graphemes(form, entry, taken), formSaid));
        }

        skipped = left;

        var document = new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement(
                ns + "lexicon",
                new XAttribute("version", "1.0"),
                new XAttribute("alphabet", "ipa"),
                new XAttribute(XNamespace.Xml + "lang", language.Value),
                lexemes));

        return document.Declaration + Environment.NewLine + document.Root;
    }

    /// <summary>What a PLS lexeme says for an entry or a form: the <c>say</c> as an alias, else the <c>ipa</c> as a phoneme.</summary>
    private static XElement? Sound(XNamespace ns, LexiconEntry entry)
        => entry.Say is { } say ? new XElement(ns + "alias", say)
            : entry.Ipa is { } ipa ? new XElement(ns + "phoneme", ipa)
            : null;

    private static XElement Lexeme(XNamespace ns, IEnumerable<string> graphemes, XElement said)
        => new(ns + "lexeme", graphemes.Select(g => new XElement(ns + "grapheme", g)), said);

    /// <summary>The word as written, then each case variant no other word has taken.</summary>
    private static IEnumerable<string> Graphemes(string written, LexiconEntry entry, HashSet<string> taken)
        => Lexicon.Spellings(written, entry).Where((spelling, i) => i == 0 || taken.Add(spelling)).ToList();

    /// <summary>Every cue of a story, in every language it is written in.</summary>
    private static IEnumerable<(string Story, string Language, string Cue)> Cues(Story story)
        => from step in story.Steps
           from language in step.Step.Languages
           from cue in step.Step.CuesFor(language)
           select (story.Slug, language, cue);

    /// <summary>Every cue of a story its tests described, in every language it is written in.</summary>
    internal static IEnumerable<(string Story, string Language, string Cue)> Cues(StepsDocument story)
        => from step in story.Steps
           from line in step.Lines ?? new Dictionary<string, LineEntry>()
           from cue in line.Value.Cues ?? []
           select (story.Slug, line.Key, cue);

    /// <summary>
    /// A word that is likely to sound wrong: two or more capitals in a row (an acronym), a digit inside
    /// letters, or a capital after a small letter (a product's name).
    /// </summary>
    internal static bool Suspicious(string word)
    {
        if (word.Length < 2)
            return false;

        var capitals = word.Count(char.IsUpper);
        var letters = word.Count(char.IsLetter);

        if (letters >= 2 && capitals >= 2 && capitals == letters)
            return true;

        if (letters > 0 && word.Any(char.IsDigit))
            return true;

        for (var i = 1; i < word.Length; i++)
        {
            if (char.IsUpper(word[i]) && char.IsLower(word[i - 1]))
                return true;
        }

        return false;
    }


    [GeneratedRegex(@"[\p{L}\p{N}]+(?:-[\p{L}\p{N}]+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Word();
}
