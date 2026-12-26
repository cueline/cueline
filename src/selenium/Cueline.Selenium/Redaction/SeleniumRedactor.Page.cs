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
    /// Puts every cover into the frames already on the page, which the registration for new documents does
    /// not reach — and into the main page, when the story is inside a frame — and leaves the browser in
    /// the frame the story was in.
    /// </summary>
    private void CoverLoadedFrames()
    {
        if (!OnMainPage(() => { CoverHere(); CoverFramesHere(); }))
            CoverFramesHere();
    }

    /// <summary>
    /// Runs <paramref name="act"/> on the main page and goes back, when the story is inside a frame.
    /// <c>false</c>, with nothing run, when it is not — or when there is no way back to where it is.
    /// </summary>
    private bool OnMainPage(Action act)
    {
        List<int>? back;

        try
        {
            back = WayBack();
        }
        catch (UnhandledAlertException)
        {
            // The application is asking something: no picture can be taken meanwhile.
            return false;
        }

        if (back is not { Count: > 0 })
            return false;

        try
        {
            _driver.SwitchTo().DefaultContent();
            act();
        }
        finally
        {
            _driver.SwitchTo().DefaultContent();

            foreach (var index in back)
                _driver.SwitchTo().Frame(index);
        }

        return true;
    }

    /// <summary>
    /// The way back from the main page to the frame the browser is in, as the index of each frame in its
    /// parent — empty on the main page — or <c>null</c> when there is none: a frame hosted in a shadow root
    /// has no index.
    /// </summary>
    private List<int>? WayBack()
    {
        // WebDriver cannot say where it is.
        const string Way = """
            var way = [], w = window;
            while (w !== w.parent) {
                var at = -1;
                for (var i = 0; i < w.parent.length; i++) if (w.parent[i] === w) { at = i; break; }
                if (at < 0) return null;
                way.unshift(at);
                w = w.parent;
            }
            return way;
            """;

        return Scripts.Draw(_driver, BrowserScripts.Redact, Way) is IEnumerable steps
            ? [.. steps.Cast<object>().Select(i => Convert.ToInt32(i, System.Globalization.CultureInfo.InvariantCulture))]
            : null;
    }

    /// <summary>
    /// Runs <paramref name="act"/> on the main page and goes back to the frame the story is in, wherever that
    /// is. <c>false</c>, with nothing run, when there is no way back to it.
    /// </summary>
    private bool FromTop(Action act)
    {
        if (WayBack() is not { } back)
            return false;

        try
        {
            _driver.SwitchTo().DefaultContent();
            act();
        }
        finally
        {
            _driver.SwitchTo().DefaultContent();

            foreach (var index in back)
                _driver.SwitchTo().Frame(index);
        }

        return true;
    }

    /// <summary>Brings the covers of the document the browser is in up to date and takes its places home.</summary>
    private void CoverHere()
    {
        var keys = Scripts.Draw(
            _driver,
            BrowserScripts.Redact,
            Apply() + """

            window.__cuelineRedact.update();
            var keys = window.__cuelineRedactedKeys || [];
            window.__cuelineRedactedKeys = [];
            return keys;
            """);

        if (keys is IEnumerable found)
        {
            lock (_places)
            {
                foreach (var key in found)
                    _places.Add(Convert.ToString(key, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
            }
        }
    }

    private const string Frames = """
            var roots = [document], frames = [];
            for (var i = 0; i < roots.length; i++) {
                roots[i].querySelectorAll("*").forEach(function (el) {
                    if (el.shadowRoot) roots.push(el.shadowRoot);
                    if (el.tagName === "IFRAME" || el.tagName === "FRAME") frames.push(el);
                });
            }
            return frames;
            """;

    /// <summary>
    /// The displayed frames under the document the browser is in, each with whether its parent covers it
    /// whole (a frame sandboxed without scripts, or one inside what a selector covers) and how to name it.
    /// </summary>
    private const string FramesToCheck = """
            var r = window.__cuelineRedact, roots = [document], frames = [];
            for (var i = 0; i < roots.length; i++) {
                roots[i].querySelectorAll("*").forEach(function (el) {
                    if (el.shadowRoot) roots.push(el.shadowRoot);
                    if (el.tagName === "IFRAME" || el.tagName === "FRAME")
                        frames.push([el, !!(r && r.coveredWhole && r.coveredWhole(el)), r && r.frameName ? r.frameName(el) : el.tagName.toLowerCase()]);
                });
            }
            return frames;
            """;

    /// <summary>
    /// Looks, before a picture, for frames in front of the viewer that the covers do not live in, and
    /// remembers them for <see cref="CheckFrames"/>: a frame gone by the end of the story is still caught.
    /// Leaves the browser in the frame the story was in. A look that fails is remembered too, so the
    /// report says the frames were not always checked.
    /// </summary>
    private void WatchFrames()
    {
        if (_devTools is null)
            return;

        try
        {
            if (!FromTop(() => CountFramesHere(_missed)))
                _unchecked.Add("the page was being replaced, or the story was in a frame with no way back to it");
        }
        catch (Exception e) when (e is WebDriverException or ObjectDisposedException)
        {
            _unchecked.Add(Reason(e));
        }
    }

    /// <summary>
    /// Fails the run when a frame in front of the viewer was, at any picture or at the end, one the covers do
    /// not live in: without this the report would count the places covered elsewhere and say nothing of what
    /// the frame showed. A frame its parent covers whole needs nothing inside. Only where every document is
    /// given the script (DevTools). A check that could not be made is a warning, never a quiet pass.
    /// </summary>
    private void CheckFrames()
    {
        if (_devTools is null)
            return;

        try
        {
            _driver.SwitchTo().DefaultContent();
            CountFramesHere(_missed);
        }
        catch (Exception e) when (e is WebDriverException or ObjectDisposedException)
        {
            _checkWarnings.Add(
                $"the frames on the page could not be checked at the end of the story ({Reason(e)}), so a frame the " +
                "covers did not reach may show its data. Check the film before publishing it.");
        }

        if (_unchecked.Count > 0)
        {
            _checkWarnings.Add(
                $"the frames on the page could not always be checked while the story played ({string.Join("; ", _unchecked)}), " +
                "so a frame the covers did not reach may show its data. Check the film before publishing it.");
            _unchecked.Clear();
        }

        if (_missed.Count == 0)
            return;

        var missed = string.Join(", ", _missed);

        // Reported once: closing after the failure checks again and must not report it a second time.
        _missed.Clear();

        throw new CuelineException(
            $"Redaction did not reach {missed}: what it showed was NOT covered. A driver of your own has to start Chrome " +
            "without site isolation, as SeleniumOptions.Chrome does; a frame inside what a redaction selector covers needs " +
            "nothing. Do not publish this film.");
    }

    /// <summary>
    /// Adds to <paramref name="missed"/> every displayed frame under the document the browser is in that
    /// the covers do not live in and its parent does not cover whole.
    /// </summary>
    private void CountFramesHere(ISet<string> missed)
    {
        // Run, not Draw: a document replaced halfway through is a check not made, not a frame without data.
        if (Scripts.Run(_driver, BrowserScripts.Redact, FramesToCheck) is not IEnumerable frames)
            return;

        foreach (var entry in frames.OfType<IReadOnlyList<object>>().ToList())
        {
            if (entry is not [IWebElement frame, bool coveredWhole, var name] || coveredWhole || !frame.Displayed)
                continue;

            _driver.SwitchTo().Frame(frame);

            // Asked without Run, which would put the script there first.
            if (Scripts.Executor(_driver).ExecuteScript("return !!window.__cuelineRedact;") is not true)
                missed.Add($"the frame {Convert.ToString(name, System.Globalization.CultureInfo.InvariantCulture)}");

            CountFramesHere(missed);
            _driver.SwitchTo().ParentFrame();
        }
    }

    /// <summary>Why a frame check could not be made, in words that hold nothing of the page.</summary>
    private static string Reason(Exception e) => e switch
    {
        UnhandledAlertException => "a dialog was open",
        NoSuchFrameException or StaleElementReferenceException => "a frame was replaced while it was looked at",
        WebDriverException w when Scripts.IsNavigation(w) => "the page was being replaced",
        ObjectDisposedException => "the browser was closed",
        _ => e.GetType().Name,
    };

    private void CoverFramesHere()
    {
        if (Scripts.Draw(_driver, BrowserScripts.Redact, Frames) is not IEnumerable frames)
            return;

        foreach (var frame in frames.OfType<IWebElement>().ToList())
        {
            try
            {
                _driver.SwitchTo().Frame(frame);
            }
            catch (WebDriverException e) when (e is NoSuchFrameException || Scripts.IsNavigation(e))
            {
                // Gone from the page, with whatever it showed.
                continue;
            }

            try
            {
                CoverHere();
                CoverFramesHere();
            }
            finally
            {
                _driver.SwitchTo().ParentFrame();
            }
        }
    }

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
