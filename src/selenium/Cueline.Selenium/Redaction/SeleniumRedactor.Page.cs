using System.Collections;

using OpenQA.Selenium;

namespace Cueline.Selenium;

internal partial class SeleniumRedactor
{
    /// <summary>
    /// What one redaction names. A <see cref="By"/> the page can look for itself is handed back as a query,
    /// so finding and tagging are one script: nothing is drawn anew in between, and an implicit wait of the
    /// story's own never holds the visit up. Anything else is found here and tagged at once, on its own —
    /// an element that went with its page must not take the other covers with it.
    /// </summary>
    private object[]? Tag(Func<object> find, bool quiet)
    {
        for (var attempt = 1; ; attempt++)
        {
            object? found = null;

            try
            {
                found = find();

                if (found is By by && Query(by) is { } query)
                    return query;

                Scripts.Run(_driver, BrowserScripts.Redact, "window.__cuelineRedact.tag(arguments[0]);", Elements(found).ToList());

                return null;
            }
            catch (NoSuchElementException)
            {
                // Not on the page, or not yet: nothing to cover, as with a By that matches nothing.
                return null;
            }
            catch (UnhandledAlertException)
            {
                return null;
            }
            catch (StaleElementReferenceException) when (attempt < 3)
            {
                // Drawn anew between finding it and tagging it: found again.
            }
            catch (StaleElementReferenceException) when (found is not By || quiet)
            {
                // Handed over once and gone with its page.
                return null;
            }
            catch (WebDriverException e) when (e is not StaleElementReferenceException && Scripts.IsNavigation(e))
            {
                return null;
            }
        }
    }

    /// <summary>
    /// A plain <see cref="By"/> as the page can look for it, or <c>null</c> for one only WebDriver can: a
    /// link's text, or a By of the story's own making.
    /// </summary>
    private static object[]? Query(By by)
        => by.GetType() == typeof(By) && by.Mechanism is ("css selector" or "tag name" or "xpath") && !string.IsNullOrEmpty(by.Criteria)
            ? [by.Mechanism, by.Criteria]
            : null;

    /// <summary>
    /// What a redaction found, as elements to tag: everything a <see cref="By"/> finds on the page as it is
    /// now, or the element — or elements — handed over.
    /// </summary>
    private IEnumerable<IWebElement> Elements(object found) => found switch
    {
        By by => _driver.FindElements(by),
        IWebElement element => [element],
        IEnumerable many when many.Cast<object>().All(e => e is IWebElement) => many.Cast<IWebElement>(),
        _ => throw new CuelineException(
            "A redaction in a Selenium story has to find a By or an IWebElement. Use .Redact(() => By.CssSelector(\"…\"))."),
    };

    /// <summary>
    /// The script that brings the page's covers up to what has been asked for so far, whether the page
    /// has had some of them already (an earlier visit, a registration for new documents) or none. Also
    /// gives the page the list it keeps covered places in, where Playwright would hand it a binding.
    /// </summary>
    private string Apply()
    {
        var all = PageRedactions.ToJson(_settings);

        return $$"""
            (function (all) {
                var w = window;
                if (!w.__cuelineRedact) return;
                if (typeof w.__cuelineRedacted !== "function") {
                    w.__cuelineRedactedKeys = w.__cuelineRedactedKeys || [];
                    w.__cuelineRedacted = function (key) { w.__cuelineRedactedKeys.push(key); };
                }
                var done = w.__cuelineRedactApplied || 0;
                for (var i = done; i < all.length; i++) w.__cuelineRedact.configure(all[i]);
                w.__cuelineRedactApplied = Math.max(done, all.length);
            })({{all}});
            """;
    }
}
