using Cueline.Playwright;

using Microsoft.Playwright;

namespace Atlas.Example.Pages;

/// <summary>
/// The Atlas of Elsewhere — the reference site in <c>test/site</c> — described in the words a reader
/// would use rather than in selectors. Written on ids and roles, never on the words printed on the
/// page, so the same class works in every language of the site.
/// </summary>
public sealed class AtlasPage(IPlaywrightStage stage) : PlaywrightPageObject(stage)
{
    /// <summary>The address of one page of the site in one language, from the copy beside the build output.</summary>
    public static string Address(string language, string page)
        => new Uri(Path.Combine(AppContext.BaseDirectory, "site", language, page)).AbsoluteUri;

    public async Task LookUpAsync(string text)
    {
        await TypeAsync(SearchBox, text);
        await SearchBox.PressAsync("Enter");
        await Page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await Result(text).WaitForAsync();
    }

    public async Task OpenResultAsync(string name)
    {
        await ClickAsync(Result(name));
        await Title.WaitForAsync();
    }

    public async Task OpenEntryAsync(string name)
    {
        await LookUpAsync(name);
        await OpenResultAsync(name);
    }

    public Task PointAtTitleAsync() => PointAtAsync(Title);

    public async Task OpenPictureAsync()
    {
        await ClickAsync(Picture);
        await Page.Locator("#picture .frame img").WaitForAsync();
    }

    public async Task ClosePictureAsync()
    {
        await Page.Locator("#picture .close").ClickAsync();
        await Page.Locator("#picture").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
    }

    public async Task OpenSectionAsync(string section)
    {
        await ClickAsync(Contents(section));
        await PointAtAsync(Heading(section));
    }

    public Task PointAtLanguagesAsync() => PointAtAsync(Languages);

    public async Task SwitchLanguageAsync(string language)
    {
        await ClickAsync(Language(language));
        await Page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await PointAtAsync(Title);
    }

    public ILocator SearchForm => Page.Locator("form.search");

    public ILocator SearchBox => Page.Locator("#q");

    public ILocator Result(string name) => Page.Locator("#results a.result").Filter(new() { HasText = name, Visible = true }).First;

    public ILocator Title => Page.Locator("#title");

    public ILocator Contents(string section) => Page.Locator($"[id='toc-{section}'] > a");

    public ILocator Heading(string section) => Page.Locator($"[id='{section}']");

    public ILocator Picture => Page.Locator("#figure a.picture img");

    public ILocator Languages => Page.Locator("#languages");

    public ILocator Language(string name) => Languages.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
}
