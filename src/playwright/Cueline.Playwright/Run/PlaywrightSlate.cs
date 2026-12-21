using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>The clapperboard in a Playwright page. See <see cref="SlateCard"/>.</summary>
internal static class PlaywrightSlate
{
    /// <inheritdoc cref="SlateCard.Color"/>
    public const string Color = SlateCard.Color;

    /// <inheritdoc cref="SlateCard.ClapInPageAsync"/>
    /// <param name="page">The page being recorded.</param>
    /// <param name="hold">How long to keep it up.</param>
    /// <param name="now">Reads the run clock.</param>
    /// <param name="cancellationToken">Cancels the waits.</param>
    internal static async Task<int> ClapAsync(IPage page, TimeSpan hold, Func<int> now, CancellationToken cancellationToken = default)
    {
        await BrowserScript.InjectAsync(page, BrowserScripts.Slate);

        return await SlateCard.ClapInPageAsync(expression => page.EvaluateAsync($"() => {expression}"), hold, now, cancellationToken);
    }
}
