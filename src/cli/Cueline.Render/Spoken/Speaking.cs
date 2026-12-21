using Cueline.Render.Speech;

namespace Cueline.Render.Spoken;

/// <summary>
/// One paragraph from the story's text to what an engine is handed — the same steps for a film, for
/// <c>cueline voices --sample</c> and for <c>cueline lexicon show</c>, so what the tools print is what
/// a render sends.
/// </summary>
internal static class Speaking
{
    /// <summary>
    /// Expands the paragraph's pronunciation tokens, finds its brackets and lexicon words, chooses the
    /// voice that reads it — the language's, or a role's from <c>"cast"</c>, with a paragraph's style —
    /// and puts it in a form that voice's engine understands.
    /// </summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="paragraph">The paragraph, as the story wrote it.</param>
    /// <param name="language">The language it is said in.</param>
    /// <param name="choice">The language's own voice.</param>
    /// <param name="engines">How an engine is made from its name.</param>
    /// <param name="warnings">Where to say what could not be said the way it was asked.</param>
    public static (SpokenLine Line, VoiceChoice Voice, ISpeechEngine Engine) Prepare(
        RenderConfig config,
        string paragraph,
        Language language,
        VoiceChoice choice,
        Func<string, ISpeechEngine> engines,
        ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(paragraph);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(engines);
        ArgumentNullException.ThrowIfNull(warnings);

        var utterance = Read(config, paragraph, language, warnings);
        var voice = utterance.Role is null ? choice : config.VoiceFor(language, utterance.Role);

        if (utterance.Style is { } style)
            voice = Styled(config, voice, style, warnings);

        var engine = engines(voice.Engine);
        var line = SpeechAdapter.Adapt(utterance, engine.CapabilitiesFor(voice), language, $"{voice.Engine} voice '{voice.Voice}'", warnings);

        if (string.IsNullOrWhiteSpace(line.Canonical))
            throw new RenderException(
                $"A paragraph in '{language}' has nothing to say once its brackets are taken out: \"{paragraph}\". " +
                "Put the bracket in a paragraph that says something.");

        return (line, voice, engine);
    }

    /// <summary>
    /// The paragraph with its pronunciation tokens expanded, and its brackets and lexicon words found —
    /// what every voice is given, before it is put in the form one engine understands.
    /// </summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="paragraph">The paragraph, as the story wrote it.</param>
    /// <param name="language">The language it is said in.</param>
    /// <param name="warnings">Where to say which words were seen and deliberately left alone.</param>
    public static Utterance Read(RenderConfig config, string paragraph, Language language, ICollection<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        return Directives.Read(new Pronunciation(config.Pronounce).Expand(paragraph, language), language, config.Lexicon, warnings);
    }

    /// <summary>
    /// The voice in the style a paragraph asks for — which only Cueline's own Azure engine understands;
    /// any other voice is kept as it is, with a warning. A cacheAs name stands for the voice as it was
    /// configured; a paragraph in another style is a different clip, so the style goes after that name
    /// too, or it would be found as the plain one.
    /// </summary>
    private static VoiceChoice Styled(RenderConfig config, VoiceChoice voice, string style, ICollection<string> warnings)
    {
        if (voice.Engine != CloudEngines.Azure || config.Engines.ContainsKey(CloudEngines.Azure))
        {
            warnings.Add($"[[style:{style}]] is understood only by \"azure\" voices; {voice.Engine} reads the paragraph in its own way.");
            return voice;
        }

        return voice.Style == style
            ? voice
            : voice with { Style = style, CacheAs = voice.CacheAs is null ? null : $"{voice.CacheAs}@style={style}" };
    }
}
