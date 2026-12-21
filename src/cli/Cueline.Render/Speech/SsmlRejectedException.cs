namespace Cueline.Render.Speech;

/// <summary>
/// A service refused a paragraph (HTTP 400) that carried an element the voice may not support —
/// <c>phoneme</c>, <c>lang</c> or <c>emphasis</c>. Documentation does not say for every voice and
/// locale which of them it takes, so the narrator answers this by saying the paragraph once more with
/// those elements turned into plain text (see <see cref="Spoken.SpokenLine.Downgraded"/>), instead
/// of stopping a render halfway through.
/// </summary>
internal sealed class SsmlRejectedException : RenderException
{
    /// <inheritdoc cref="SsmlRejectedException"/>
    public SsmlRejectedException(string service, string voice, IReadOnlyList<string> elements, string detail)
        : base($"{service} refused the request for voice '{voice}' (HTTP 400), which contained " +
               $"{string.Join(", ", elements.Select(e => $"<{e}>"))}.{detail}")
    {
        Voice = voice;
        Elements = elements;
    }

    /// <summary>The voice that refused it.</summary>
    public string Voice { get; }

    /// <summary>The elements the request carried that the voice may not support.</summary>
    public IReadOnlyList<string> Elements { get; }
}
