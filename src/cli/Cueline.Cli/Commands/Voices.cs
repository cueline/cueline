using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Cli.Commands;

/// <summary>
/// Which voices there are, and what one of them sounds like — before a whole film is paid for.
/// <para>
/// So a voice can be chosen without a provider's catalogue or a rendered film: <c>cueline voices --lang pl</c>
/// lists the names this project's engine accepts; <c>cueline voices --sample pl</c> says one sentence in the
/// voice and prints where the file is.
/// </para>
/// </summary>
internal static class Voices
{
    /// <summary>Lists voices, or says a sample, for the project found from the current folder.</summary>
    public static async Task<int> RunAsync(string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var from = Directory.GetCurrentDirectory();
        var root = ProjectRoot.Find(from) ?? from;
        var project = ProjectConfig.Load(root);
        var render = project.ForRendering(root);

        var engine = Arguments.Option(options, "--engine");
        var voice = Arguments.Option(options, "--voice");
        var rate = Arguments.Option(options, "--rate");

        if (Arguments.Language(options, "--sample") is { } language)
        {
            var paths = ProjectPaths.For(root, project);

            paths.EnsureCache();

            var warnings = new List<string>();
            var file = await SampleAsync(
                render, Choice(render, language, engine, voice, rate), language, Path.Combine(paths.Cache, "samples"),
                text: Arguments.Option(options, "--text"), warnings: warnings);

            Console.WriteLine($"sample     {file}");

            if ((engine ?? render.Voices.GetValueOrDefault(language)?.Engine) == CloudEngines.OpenAi)
                Console.Error.WriteLine($"sample     {CloudEngines.OpenAiNotice}");

            foreach (var warning in warnings.Distinct(StringComparer.Ordinal))
                Console.Error.WriteLine($"pronounce  {warning}");

            if (options.Contains("--play"))
                Play(file);

            return 0;
        }

        return await ListAsync(render, Arguments.Language(options, "--lang"), engine, Console.Out);
    }

    /// <summary>
    /// Lists the voices of each language's engine — or of <paramref name="engine"/> — for
    /// <paramref name="language"/> or every language the project ships; the voice in use is starred.
    /// </summary>
    public static async Task<int> ListAsync(RenderConfig render, Language? language, string? engine, TextWriter output, HttpClient? http = null)
    {
        ArgumentNullException.ThrowIfNull(render);
        ArgumentNullException.ThrowIfNull(output);

        var asked = engine is not null
            ? [(engine, language?.Value, (string?)null)]
            : (language is { } only ? [only] : render.Languages)
                .Select(l => render.Voices.TryGetValue(l, out var v) ? (v.Engine, (string?)l.Value, (string?)v.Voice) : ("piper", l.Value, null))
                .ToList();

        foreach (var (name, lang, current) in asked)
        {
            if (CloudEngines.CatalogFor(name, render, http) is not { } catalog)
            {
                output.WriteLine(
                    $"{name,-10} {lang ?? "all"}: '{name}' is a program this project defines, and Cueline cannot ask it which " +
                    "voices it has. Its own documentation says.");

                continue;
            }

            var voices = await catalog.ListVoicesAsync(lang, CancellationToken.None);

            output.WriteLine($"{name,-10} {lang ?? "all languages"} — {voices.Count} voice(s)");

            foreach (var voice in voices)
            {
                // cueline.json may give a Windows voice its full name, "Microsoft Paulina".
                var used = name == CloudEngines.Windows && current is not null
                    ? WindowsSpeechEngine.Names(current, voice)
                    : string.Equals(voice.Id, current, StringComparison.OrdinalIgnoreCase);
                var mark = used ? "*" : " ";

                output.WriteLine($"  {mark} {voice.Id,-36} {voice.Language,-12} {voice.Description}");
            }

            if (name == "piper")
                output.WriteLine("  Piper needs the voice on disk first: cueline install piper --voice <voice>");

            foreach (var caution in voices.Select(v => VoiceChoices.Caution(name, v.Id)).OfType<string>().Distinct(StringComparer.Ordinal))
                output.WriteLine($"  {caution}");
        }

        output.WriteLine();
        output.WriteLine("Hear one: cueline voices --sample <lang> [--engine <engine> --voice <voice>]");

        return 0;
    }

    /// <summary>
    /// The voice to say a sample in: the project's voice for the language, with anything given on the
    /// command line taking its place — so a voice can be heard before it is written into the file.
    /// </summary>
    public static VoiceChoice Choice(RenderConfig render, Language language, string? engine, string? voice, string? rate)
    {
        ArgumentNullException.ThrowIfNull(render);

        render.Voices.TryGetValue(language, out var configured);

        // The configured voice's settings go with it only while its engine is the one used.
        var kept = engine is null || engine == configured?.Engine ? configured : null;
        var chosenEngine = engine ?? configured?.Engine;
        var chosenVoice = voice ?? kept?.Voice;

        if (chosenEngine is null || chosenVoice is null)
            throw new RenderException(
                $"No voice to sample for '{language}'. Add it to \"voices\" in cueline.json, or name one: " +
                "cueline voices --sample <lang> --engine azure --voice en-US-AvaNeural");

        var choice = WithSettings(new VoiceChoice(chosenEngine, chosenVoice), kept, rate);

        CheckSettings(choice, render, language);

        return choice;
    }

    /// <summary>
    /// The choice with the configured voice's settings it keeps, and the rate from the command line.
    /// The configured voice's "cacheAs" goes with it as it is, so the cache key shown is the one a
    /// render uses: with it a render finds the clips already paid for, and a key without it says they
    /// would all be said again. Another voice or another rate is another clip.
    /// </summary>
    private static VoiceChoice WithSettings(VoiceChoice choice, VoiceChoice? kept, string? rate)
    {
        if (kept is null)
            return choice with { Rate = rate };

        return choice with
        {
            Rate = rate ?? kept.Rate,
            Style = kept.Style,
            Model = kept.Model,
            CacheAs = rate is null && choice.Voice == kept.Voice ? kept.CacheAs : null,
        };
    }

    /// <summary>Checks a voice's settings the way cueline.json's are checked.</summary>
    private static void CheckSettings(VoiceChoice choice, RenderConfig render, Language language)
    {
        if (CloudEngines.IsBuiltIn(choice.Engine, render))
            CloudEngines.Check(choice, language);
        else if (choice.HasSettings)
            // The same rule as in cueline.json: a program would ignore the rate, and the sample would
            // sound like something the setting never changed.
            throw new RenderException(
                $"--rate is understood only by the built-in engines {string.Join(", ", CloudEngines.Names)}; " +
                $"'{choice.Engine}' would ignore it. Leave it out, or pass the pace in the engine's own \"args\".");
    }

    /// <summary>
    /// Says one sentence in a voice into <paramref name="folder"/> and returns the file. A sample
    /// already said in the same voice with the same settings is not paid for again.
    /// <para>
    /// <paramref name="text"/> is said instead of the stock sentence — through the project's
    /// pronunciation tokens, lexicon and brackets, exactly as a film would say it, so a lexicon entry
    /// can be heard before a film is made with it.
    /// </para>
    /// </summary>
    public static async Task<string> SampleAsync(
        RenderConfig render,
        VoiceChoice choice,
        Language language,
        string folder,
        Func<string, ISpeechEngine>? engines = null,
        string? text = null,
        ICollection<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(render);
        ArgumentNullException.ThrowIfNull(choice);

        var made = engines ?? CloudEngines.For(render);
        var (line, spoken, engine) = Speaking.Prepare(render, text ?? Sentence(language), language, choice, made, warnings ?? []);
        var key = SpeechKey.For(line.Canonical, spoken.Engine, await engine.CacheVoiceAsync(spoken, CancellationToken.None), language);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..8].ToLowerInvariant();
        var file = Path.Combine(folder, $"{Safe(language)}-{Safe(spoken.Engine)}-{Safe(spoken.Voice)}-{hash}.{engine.Extension}");

        if (File.Exists(file) && new FileInfo(file).Length > 0)
            return file;

        Directory.CreateDirectory(folder);

        var partial = file + ".part";

        try
        {
            await engine.SpeakAsync(new SpeechRequest(line, spoken, language, partial), CancellationToken.None);

            File.Move(partial, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(partial))
                File.Delete(partial);
        }

        return file;
    }

    /// <summary>One sentence to hear a voice by, in its own language where there is one.</summary>
    public static string Sentence(Language language)
        => Sentences.GetValueOrDefault(language.Primary, EnglishSentence);

    private const string EnglishSentence = "Hello. This is how the narrator of your films sounds — calm, clear and unhurried.";

    /// <summary>The sentence of each language that has one, by primary subtag.</summary>
    private static readonly Dictionary<string, string> Sentences = new(StringComparer.Ordinal)
    {
        ["pl"] = "Dzień dobry. Tak brzmi lektor Twoich filmów — spokojnie, wyraźnie i bez pośpiechu.",
        ["de"] = "Guten Tag. So klingt die Stimme Ihrer Filme — ruhig, deutlich und ohne Eile.",
        ["fr"] = "Bonjour. Voici la voix de vos films : calme, claire et sans précipitation.",
        ["es"] = "Hola. Así suena la voz de tus vídeos: tranquila, clara y sin prisa.",
        ["it"] = "Buongiorno. Ecco la voce dei tuoi video: calma, chiara e senza fretta.",
        ["pt"] = "Olá. Esta é a voz dos seus vídeos: calma, clara e sem pressa.",
        ["nl"] = "Goedendag. Zo klinkt de stem van je films: rustig, duidelijk en zonder haast.",
        ["cs"] = "Dobrý den. Takto zní hlas vašich videí — klidně, zřetelně a bez spěchu.",
        ["uk"] = "Добрий день. Так звучить голос ваших відео — спокійно, чітко і без поспіху.",
    };

    private static string Safe(string part)
        => new([.. part.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')]);

    /// <summary>
    /// Opens the file in whatever plays audio on this machine. Only when asked, and a machine with
    /// nothing to play it on is told where the file is instead — the path was printed already.
    /// </summary>
    private static void Play(string file)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.Error.WriteLine($"sample     nothing here plays audio ({ex.Message}); open the file above yourself");
        }
    }
}
