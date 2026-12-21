using System.Text.Json.Nodes;

using OpenQA.Selenium.DevTools;

namespace Cueline.Selenium;

/// <summary>
/// A picture of a part of the visible page, through the DevTools protocol. The protocol counts a clip from
/// the top of the document, and everything here is measured from the top of the window, so how far the page
/// is scrolled is added — as Playwright adds it.
/// </summary>
internal static class PageClip
{
    /// <summary>The picture as a PNG, or <c>null</c> when the browser took none.</summary>
    public static async Task<byte[]?> ShootAsync(DevToolsSession devTools, double x, double y, double width, double height)
    {
        var metrics = await devTools.SendCommand("Page.getLayoutMetrics", new JsonObject());
        var viewport = metrics?.GetProperty("cssVisualViewport")
            ?? throw new CuelineException("The browser did not say how far the page is scrolled.");

        var shot = await devTools.SendCommand("Page.captureScreenshot", new JsonObject
        {
            ["format"] = "png",
            ["clip"] = new JsonObject
            {
                ["x"] = x + viewport.GetProperty("pageX").GetDouble(),
                ["y"] = y + viewport.GetProperty("pageY").GetDouble(),
                ["width"] = width,
                ["height"] = height,
                ["scale"] = 1,
            },
        });

        return shot is { } answer && answer.TryGetProperty("data", out var data)
            ? Convert.FromBase64String(data.GetString() ?? string.Empty)
            : null;
    }
}
