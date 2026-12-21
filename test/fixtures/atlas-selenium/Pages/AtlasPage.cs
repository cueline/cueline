using Cueline.Selenium;

using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Atlas.Selenium.Example.Pages;

/// <summary>
/// The Atlas of Elsewhere — the reference site in <c>test/site</c> — the Selenium twin of the
/// Playwright example's <c>AtlasPage</c>, with the same methods. Every element is a <see cref="By"/>
/// looked up when the action runs, so one instance keeps working after the browser moves to another page.
/// </summary>
public sealed class AtlasPage(ISeleniumStage stage) : SeleniumPageObject(stage)
{
    /// <summary>The address of one page of the site in one language, from the copy beside the build output.</summary>
    public static string Address(string language, string page)
        => new Uri(Path.Combine(AppContext.BaseDirectory, "site", language, page)).AbsoluteUri;

    public async Task LookUpAsync(string text)
    {
        var before = Driver.Url;

        await TypeAsync(SearchBox, text);
        Find(SearchBox).SendKeys(Keys.Enter);
        Until(d => d.Url != before);
        await ExpectVisibleAsync(Result(text));
    }

    public async Task OpenResultAsync(string name)
    {
        await ClickAsync(Result(name));
        await ExpectVisibleAsync(Title);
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
        await ExpectVisibleAsync(By.CssSelector("#picture .frame img"));
    }

    public async Task ClosePictureAsync()
    {
        Find(By.CssSelector("#picture .close")).Click();
        await ExpectHiddenAsync(By.Id("picture"));
    }

    public async Task OpenSectionAsync(string section)
    {
        await ClickAsync(Contents(section));
        await PointAtAsync(Heading(section));
    }

    public Task PointAtLanguagesAsync() => PointAtAsync(Languages);

    public async Task SwitchLanguageAsync(string language)
    {
        var before = Driver.Url;

        await ClickAsync(Language(language));
        Until(d => d.Url != before);
        await PointAtAsync(Title);
    }

    public By SearchForm => By.CssSelector("form.search");

    public By SearchBox => By.Id("q");

    public By Result(string name) => By.XPath($"//ul[@id='results']/li[not(@hidden)]//a[@class='result' and normalize-space()='{name}']");

    public By Title => By.Id("title");

    public By Contents(string section) => By.CssSelector($"[id='toc-{section}'] > a");

    public By Heading(string section) => By.CssSelector($"[id='{section}']");

    public By Picture => By.CssSelector("#figure a.picture img");

    public By Languages => By.Id("languages");

    public By Language(string name) => By.XPath($"//nav[@id='languages']/a[normalize-space()='{name}']");

    private void Until(Func<IWebDriver, bool> condition) => new WebDriverWait(Driver, TimeSpan.FromSeconds(30)).Until(condition);
}
