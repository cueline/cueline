namespace Cueline.Render.Speech;

/// <summary>An engine that can say which voices it has.</summary>
internal interface IVoiceCatalog
{
    /// <summary>
    /// The voices it has, only those for <paramref name="language"/> when one is given — <c>"pl"</c>
    /// matches <c>pl-PL</c> and <c>pl_PL</c> alike.
    /// </summary>
    Task<IReadOnlyList<VoiceInfo>> ListVoicesAsync(string? language, CancellationToken cancellationToken);
}
