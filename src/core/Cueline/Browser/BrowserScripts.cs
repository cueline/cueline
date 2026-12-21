using System.Globalization;
using System.Reflection;

namespace Cueline;

/// <summary>
/// The scripts Cueline draws into a browser page, named once for both browser packages: the files live
/// beside this class and are embedded in each browser package under its own prefix.
/// </summary>
internal static class BrowserScripts
{
    /// <summary>The cursor: <c>window.__cuelineCursor</c>.</summary>
    public const string Cursor = "cursor.js";

    /// <summary>The light and the travel to a target: <c>window.__cuelineLook</c>.</summary>
    public const string Look = "look.js";

    /// <summary>The clapperboard: <c>window.__cuelineSlate</c>.</summary>
    public const string Slate = "slate.js";

    /// <summary>The notice to the application that it is filmed: <c>window.cuelineRecording</c>.</summary>
    public const string Filming = "filming.js";

    /// <summary>The covers over redacted data: <c>window.__cuelineRedact</c>.</summary>
    public const string Redact = "redact.js";

    /// <summary>
    /// How browsers word a document thrown away under a running script. Chromium adds "most likely
    /// because of a navigation" and the others do not always, so only the shared beginning is matched.
    /// </summary>
    public const string ContextDestroyed = "Execution context was destroyed";

    /// <summary>
    /// The statement that tells <c>cursor.js</c> how to draw the click ring: <c>window.__cuelineClick</c>.
    /// It has to run before the cursor script draws a ring, on every document.
    /// </summary>
    /// <param name="click">The ring's look.</param>
    public static string ClickMarkSetting(ClickMark click)
    {
        ArgumentNullException.ThrowIfNull(click);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"window.__cuelineClick = {{ color: '{click.Css}', size: {click.Size}, shown: {(click.Shown ? "true" : "false")} }};");
    }

    private static readonly Dictionary<string, string> Cache = new(StringComparer.Ordinal);

    /// <summary>
    /// A script's text, read once out of <paramref name="assembly"/>. A hard failure when it is missing:
    /// the name is a string, and a renamed file breaks nothing at compile time and everything in the
    /// middle of a recording.
    /// </summary>
    /// <param name="assembly">The package the script is embedded in.</param>
    /// <param name="file">The script's file name, one of the constants here.</param>
    public static string Read(Assembly assembly, string file)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var package = assembly.GetName().Name;
        var name = $"{package}.Browser.{file}";

        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var known))
                return known;

            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new CuelineException($"'{name}' is missing from the {package} assembly.");
            using var reader = new StreamReader(stream);

            return Cache[name] = reader.ReadToEnd();
        }
    }
}
