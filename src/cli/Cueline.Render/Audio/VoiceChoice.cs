namespace Cueline.Render;

/// <summary>Which engine reads a language, and in whose voice — and, for the engines that understand them, how.</summary>
internal sealed record VoiceChoice(string Engine, string Voice)
{
    /// <summary>How fast: <c>"-8%"</c>, <c>"+10%"</c> or a multiplier such as <c>"0.92"</c>. <c>null</c> is the voice's own pace.</summary>
    public string? Rate { get; init; }

    /// <summary>A speaking style (Azure, OpenAI). <c>null</c> is none.</summary>
    public string? Style { get; init; }

    /// <summary>A model (ElevenLabs, OpenAI). <c>null</c> is the engine's default.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// What the speech cache calls this voice instead of what <see cref="CacheVoice"/> would make it
    /// — <c>"cacheAs"</c> in <c>cueline.json</c>. <c>null</c> nearly always.
    /// </summary>
    public string? CacheAs { get; init; }

    /// <summary>Whether anything beyond the engine and the voice was chosen.</summary>
    public bool HasSettings => Rate is not null || Style is not null || Model is not null;

    /// <summary>
    /// The voice as the speech cache keys it: the voice alone when nothing else was chosen — so a
    /// clip made before settings existed is still found — and with every setting after it otherwise,
    /// because a slower reading of the same sentence is a different clip.
    /// <para>
    /// <see cref="CacheAs"/> overrides both. It exists for one move: from an engine of a project's own
    /// (a script that read every voice at -8%, say) to a built-in one set to sound the same. Keyed as
    /// before, every clip already said is found; keyed with the rate, every one is paid for again.
    /// </para>
    /// </summary>
    public string CacheVoice
        => CacheAs
            ?? (HasSettings
                ? $"{Voice}@{string.Join(",", Settings())}"
                : Voice);

    private IEnumerable<string> Settings()
    {
        if (Rate is not null)
            yield return $"rate={Rate.Trim()}";

        if (Style is not null)
            yield return $"style={Style.Trim()}";

        if (Model is not null)
            yield return $"model={Model.Trim()}";
    }
}
