using Cueline;
using Cueline.Playwright;

using Microsoft.Playwright;

namespace McpFixture.Pages;

/// <summary>The notes page, through the camera: a page object that inherits PlaywrightPageObject.</summary>
public sealed class NotesPage(IPlaywrightStage stage) : PlaywrightPageObject(stage)
{
    /// <summary>The page, from beside the assembly.</summary>
    public static string Address => new Uri(Path.Combine(AppContext.BaseDirectory, "notes.html")).AbsoluteUri;

    public Task TitleAsync(string title) => TypeAsync(Page.GetByLabel("Title"), title);

    public Task SaveAsync() => ClickAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Save" }));

    /// <summary>A button the page does not have, waited for briefly — the failure the tests read back.</summary>
    public Task PublishAsync()
        => Page.GetByRole(AriaRole.Button, new() { Name = "Publish" }).ClickAsync(new() { Timeout = 2_000 });
}
