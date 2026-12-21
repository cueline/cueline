namespace Cueline.Playwright;

/// <summary>How a run is set up, before a single step happens.</summary>
public sealed record PlaywrightOptions : StoryOptions
{
    /// <summary>Where the story begins. Anything Playwright can navigate to, including a local file.</summary>
    public string? Url { get; init; }

    /// <summary>
    /// Whether the browser is hidden. Recording works either way — screen capture here does not
    /// need a screen — so the visible window is for watching a story go wrong, not for filming it.
    /// </summary>
    public bool Headless { get; init; } = true;

    /// <summary>
    /// When the page travels to a step's target, or <c>null</c> to take the project's
    /// (<c>"look": { "scroll": ... }</c>, only when needed if it says nothing). See <see cref="Cueline.Scroll"/>.
    /// </summary>
    public Scroll? Scroll { get; init; }

    /// <summary>
    /// The browser's locale, for example <c>"pl-PL"</c>, or <c>null</c> for Playwright's default.
    /// <para>
    /// It decides what the page cannot: how the browser's own controls show a date or a number, the
    /// <c>Accept-Language</c> it sends and <c>navigator.language</c>. It is set twice, on the browser
    /// (<c>--lang</c>, for the controls) and on the context (for everything else). A film in Polish recorded in an
    /// English browser shows <c>10/12/2026</c> in every date field, whatever the application itself
    /// renders.
    /// </para>
    /// </summary>
    public string? Locale { get; init; }

    /// <summary>
    /// Script to run in the page before it loads anything of its own, or <c>null</c> for none.
    /// <para>
    /// For what has to be true from the very first frame rather than from after a reload: the
    /// interface's language, a feature flag, a stored preference. Setting it afterwards and
    /// reloading works and costs a reload on camera; setting it here costs nothing and the film
    /// opens already correct.
    /// </para>
    /// <para>
    /// Runs again on every navigation and on every new take, because a fresh browser context has
    /// fresh storage and would otherwise open in whatever state the application defaults to.
    /// </para>
    /// </summary>
    public string? InitScript { get; init; }
}
