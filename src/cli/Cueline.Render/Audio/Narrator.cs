using System.Globalization;

using Cueline.Artifacts;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Render;

/// <summary>
/// Makes the narration, before anything is recorded.
/// <para>
/// This ordering is the whole design. Speech first means the picture can wait for the sentence —
/// a step that finishes early holds on screen until the narrator is done. Recording first and
/// fitting words afterwards produces a sped-up test with commentary, and no amount of editing turns
/// one into the other.
/// </para>
/// </summary>
internal sealed class Narrator
{
    private readonly RenderConfig _config;
    private readonly Func<string, ISpeechEngine> _engines;
    private readonly IDurationProbe _probe;
    private readonly SpeechCache _cache;

    private readonly HashSet<string> _noticed = new(StringComparer.Ordinal);

    /// <inheritdoc cref="Narrator"/>
    public Narrator(
        RenderConfig config,
        Func<string, ISpeechEngine>? engines = null,
        IDurationProbe? probe = null,
        SpeechCache? cache = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _engines = engines ?? CloudEngines.For(_config);
        _probe = probe ?? new FilmProbe();
        _cache = cache ?? new SpeechCache(config.CacheDirectory
            ?? throw new ArgumentException("A narrator needs a cache: set CacheDirectory or pass one.", nameof(config)));
    }

    /// <summary>Speaks a whole story, in every language it is written in.</summary>
    public async Task<NarrationResult> SpeakAsync(
        StepsDocument steps,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        var spokenIn = Check(steps);
        var languages = new Dictionary<string, VoiceLanguage>(StringComparer.Ordinal);
        var longest = new Dictionary<string, int>(StringComparer.Ordinal);
        var report = new Counters();
        var warnings = new List<string>();

        foreach (var language in spokenIn)
        {
            var choice = _config.VoiceFor(language);

            // Here rather than where a clip is said: a film made from cached clips is published all the same.
            if (choice.Engine == CloudEngines.Windows && CloudEngines.IsBuiltIn(choice.Engine, _config) && _noticed.Add(choice.Engine))
                Console.Error.WriteLine($"speech     {WindowsSpeechEngine.PublishingNotice}");

            var spoken = new List<VoiceStepEntry>();
            var narrators = new List<VoiceNarrator>();

            foreach (var step in steps.Steps)
            {
                if (step.N is not { } number || Paragraphs(step, language) is not { Count: > 0 } paragraphs)
                    continue;

                var entry = await SpeakAsync(
                    paragraphs, number, language, choice, outputDirectory, narrators, report, warnings, cancellationToken);

                spoken.Add(entry);

                var key = number.ToString(CultureInfo.InvariantCulture);

                if (!longest.TryGetValue(key, out var known) || entry.Ms > known)
                    longest[key] = entry.Ms;
            }

            languages[language] = new VoiceLanguage(choice.Voice, spoken) { Narrators = [.. narrators.Distinct()] };
        }

        var document = new VoiceDocument(Json.FormatVersion, steps.Slug, languages, longest);

        Json.Write(document, outputDirectory, VoiceFile.FileName);

        return new NarrationResult(document, report.Cached, report.Spoken, report.Characters)
        {
            Warnings = [.. warnings.Distinct(StringComparer.Ordinal)],
        };
    }

    private async Task<VoiceStepEntry> SpeakAsync(
        IReadOnlyList<string> paragraphs,
        int number,
        Language language,
        VoiceChoice choice,
        string outputDirectory,
        List<VoiceNarrator> narrators,
        Counters report,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        var clips = new List<VoiceClip>(paragraphs.Count);
        var marks = new Dictionary<string, int>(StringComparer.Ordinal);
        var total = 0;

        for (var i = 0; i < paragraphs.Count; i++)
        {
            var (line, voice, engine) = Prepare(paragraphs[i], language, choice, warnings);
            narrators.Add(new VoiceNarrator(voice.Engine, voice.Voice));
            CachedClip clip;
            IReadOnlyList<VoiceWord>? words;

            try
            {
                (clip, words) = await FindOrSpeakAsync(line, voice, engine, language, report, cancellationToken);
            }
            catch (SsmlRejectedException rejected)
            {
                // Said once more with what the voice refused turned into text, and kept under the key of
                // that text. Next time the first request is refused again (a refusal costs nothing), and
                // the plain clip is then found.
                var plain = line.Downgraded();

                warnings.Add(
                    $"{voice.Engine} voice '{rejected.Voice}' refused {string.Join(", ", rejected.Elements.Select(e => $"<{e}>"))}; " +
                    $"\"{plain.PlainText.Trim()}\" was said with those words as text instead.");

                (clip, words) = await FindOrSpeakAsync(plain, voice, engine, language, report, cancellationToken);
            }

            var relative = Path.Combine("voice", language, $"{number}-{i}.{engine.Extension}");
            var destination = Path.Combine(outputDirectory, relative);

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(clip.Path, destination, overwrite: true);

            // Something reads the words — a subtitle that follows the narrator, a word the step does
            // something on — so there have to be some: the engine's own, or estimated where it could
            // not tell. Never a new clip to get them.
            var marked = WordMarks.Any(paragraphs[i]);
            bool? estimated = null;

            // In order and inside the clip, each word ending where the next begins at the latest:
            // Google says only when a word starts, and a service's last word may outrun the file.
            if (words is { Count: > 0 })
                words = WordTimes.Normalize(words, clip.Ms);

            if ((_config.WordByWordSubtitles || marked) && words is not { Count: > 0 })
            {
                words = WordTimes.Estimate(line.PlainText, clip.Ms);
                estimated = true;
            }

            if (marked)
            {
                var pronunciation = new Pronunciation(_config.Pronounce);
                var written = pronunciation.WriteTokens(paragraphs[i]);
                var aligned = WordTimes.Align(Directives.Write(written), words, clip.Ms);

                foreach (var (name, word) in Directives.Anchors(written))
                {
                    if (aligned.Count > 0)
                        marks[name] = total + aligned[Math.Clamp(word, 0, aligned.Count - 1)].StartMs;
                }
            }

            var keep = _config.WordTimings || _config.WordByWordSubtitles || marked;

            clips.Add(new VoiceClip(relative.Replace('\\', '/'), clip.Ms, keep ? words : null, keep ? estimated : null));
            total += clip.Ms;

            // A paragraph break is a breath. It lengthens the step, so the recorder has to know
            // about it or the picture will move on while the narrator is still between sentences.
            if (i < paragraphs.Count - 1)
                total += _config.ParagraphPauseMs;
        }

        return new VoiceStepEntry(number, total, clips, marks.Count > 0 ? marks : null);
    }

    /// <summary>
    /// One paragraph made ready to say: its pronunciation tokens expanded, its brackets and lexicon
    /// words found, the voice that reads it chosen, and everything put in a form that voice's engine
    /// understands.
    /// </summary>
    internal (SpokenLine Line, VoiceChoice Voice, ISpeechEngine Engine) Prepare(
        string paragraph, Language language, VoiceChoice choice, ICollection<string> warnings)
        => Speaking.Prepare(_config, paragraph, language, choice, _engines, warnings);

    /// <summary>
    /// The clip for a line from the cache, or said now and kept there — keyed by what is said, not how it
    /// is sent: a word said through <c>sub</c> or substituted into the text is the same clip.
    /// </summary>
    private async Task<(CachedClip Clip, IReadOnlyList<VoiceWord>? Words)> FindOrSpeakAsync(
        SpokenLine line, VoiceChoice voice, ISpeechEngine engine, Language language, Counters report, CancellationToken cancellationToken)
    {
        var key = SpeechKey.For(line.Canonical, voice.Engine, await engine.CacheVoiceAsync(voice, cancellationToken), language);

        if (_cache.Find(key, engine.Extension) is { } clip)
        {
            report.Cached++;

            return (clip, _cache.FindWords(key));
        }

        var said = await SpeakAsync(line, key, engine, voice, language, cancellationToken);

        report.Spoken++;
        report.Characters += line.PlainText.Length;

        return said;
    }

    private async Task<(CachedClip Clip, IReadOnlyList<VoiceWord>? Words)> SpeakAsync(
        SpokenLine line,
        string key,
        ISpeechEngine engine,
        VoiceChoice choice,
        Language language,
        CancellationToken cancellationToken)
    {
        // In the project's own cache when it has one, so a run that dies leaves nothing in the
        // system's temporary folder — and what it leaves in the cache is pruned with the rest.
        var folder = _config.TemporaryDirectory ?? Path.GetTempPath();

        Directory.CreateDirectory(folder);

        var temporary = Path.Combine(folder, $"cueline-{Guid.NewGuid():N}.{engine.Extension}");

        NoticeCloud(choice.Engine);

        try
        {
            var result = await engine.SpeakAsync(
                new SpeechRequest(line, choice, language, temporary) { WordTimings = _config.WordTimings }, cancellationToken);

            var ms = await _probe.MeasureAsync(temporary, cancellationToken);
            var clip = _cache.Add(key, engine.Extension, temporary, ms);

            if (result.Words is { Count: > 0 } words)
                _cache.AddWords(key, words);

            return (clip, result.Words);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    /// <summary>Says once, before the first sentence goes out, which service the narration's text is sent to.</summary>
    private void NoticeCloud(string engine)
    {
        if (CloudEngines.IsBuiltIn(engine, _config) && engine is not (CloudEngines.Windows or CloudEngines.CuelineVoice) && _noticed.Add(engine))
        {
            var provider = engine switch
            {
                CloudEngines.Azure => "Azure AI Speech",
                CloudEngines.ElevenLabs => "ElevenLabs",
                CloudEngines.Google => "Google Cloud Text-to-Speech",
                _ => "OpenAI",
            };

            Console.Error.WriteLine(
                $"speech     narration text is sent to {provider}; redaction does not cover it, so keep secrets and personal data out of it");

            if (engine == CloudEngines.OpenAi)
                Console.Error.WriteLine($"speech     {CloudEngines.OpenAiNotice}");
        }
    }

    private static IReadOnlyList<string>? Paragraphs(StepEntry step, Language language)
        => step.Lines is not null && step.Lines.TryGetValue(language, out var line) ? line.Cues : null;

    /// <summary>
    /// Refuses a language the project does not ship. A story saying something in <c>"eng"</c> when
    /// the project ships <c>"en"</c> is a typo, and the alternative to stopping here is a film in
    /// a language nobody asked for, discovered by watching it.
    /// </summary>
    /// <returns>The languages of <paramref name="steps"/>, each one the project ships.</returns>
    private List<Language> Check(StepsDocument steps)
    {
        var languages = new List<Language>(steps.Languages.Count);

        foreach (var written in steps.Languages)
        {
            // Compared as written, not parsed: the project's languages are canonical, and a file
            // that spells one differently was not made for this project.
            if (!_config.Languages.Any(l => l.Value == written))
                throw new RenderException(
                    $"Story '{steps.Slug}' says something in '{written}', which this project does " +
                    $"not ship. Its languages are: {string.Join(", ", _config.Languages)}.");

            languages.Add(Language.Parse(written));
        }

        return languages;
    }

    private sealed class Counters
    {
        public int Cached { get; set; }

        public int Spoken { get; set; }

        public int Characters { get; set; }
    }
}
