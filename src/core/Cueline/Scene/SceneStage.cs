namespace Cueline;

/// <summary>The engine's own stage behind a scene, for what only that engine can film or photograph.</summary>
internal static class SceneStage
{
    /// <summary>
    /// <paramref name="scene"/> as <typeparamref name="TStage"/>, or a <see cref="CuelineException"/> that
    /// says what was asked of the wrong kind of scene — a mistake in the story worth naming.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="refusal">What only <typeparamref name="TStage"/> can do, as a sentence.</param>
    /// <param name="instead">What to use instead, as a sentence.</param>
    public static TStage As<TStage>(this IScene? scene, string refusal, string instead)
        where TStage : class, IScene
        => scene as TStage ?? throw new CuelineException(
            $"{refusal} This one is a {scene?.GetType().Name ?? "missing scene"}. {instead}");
}
