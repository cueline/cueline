using System.Reflection;
using System.Runtime.Loader;

namespace Cueline.Render.Scan;

/// <summary>
/// Finds what reads text on this machine: Windows' own OCR (<c>Windows.Media.Ocr</c>), and on any
/// other system nothing — which is said, and is not a failure.
/// <para>
/// <b>Why it is loaded rather than referenced.</b> Windows' OCR is a WinRT API, reachable from .NET
/// only from a project built for a Windows target (<c>net10.0-windows10.0.19041.0</c>), which brings
/// the Windows SDK's projection with it. The command line is one cross-platform <c>net10.0</c> tool,
/// installed the same way on Linux and macOS. So the OCR lives in its own small assembly,
/// <c>Cueline.Ocr.Windows</c>, built alongside — it compiles on Linux too, with
/// <c>EnableWindowsTargeting</c> — and carried in the tool's <c>ocr/</c> folder. Only on Windows, and
/// only when a film is scanned, is it loaded. Nothing else in Cueline ever touches a Windows type, so
/// on Linux and macOS no Windows assembly is loaded at all.
/// </para>
/// </summary>
internal static class TextReaders
{
    /// <summary>The folder beside the tool that holds the Windows OCR assembly and the projection it needs.</summary>
    public const string Folder = "ocr";

    /// <summary>The assembly's name.</summary>
    public const string AssemblyName = "Cueline.Ocr.Windows";

    /// <summary>What is said where nothing can read text.</summary>
    public const string UnavailableOnThisOs =
        "OCR scan unavailable on this OS: cueline scan reads frames with Windows' built-in OCR, which only Windows has.";

    private static readonly Lock Gate = new();
    private static Type? s_reader;
    private static string? s_from;
    private static bool s_resolving;

    /// <summary>
    /// Something that reads text, preferring <paramref name="language"/> (<c>pl</c>, <c>en-US</c>) where
    /// Windows has that OCR language — or <c>null</c>, with <paramref name="why"/> saying why not.
    /// </summary>
    /// <param name="language">The language of the film, or <c>null</c> for the user's own languages.</param>
    /// <param name="why">Why nothing reads text here; <c>null</c> when something does.</param>
    /// <param name="folder">Where the OCR assembly is; beside the tool when <c>null</c>.</param>
    public static ITextReader? ForThisMachine(string? language, out string? why, string? folder = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            why = UnavailableOnThisOs;
            return null;
        }

        try
        {
            var type = Load(folder);
            var create = type.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)
                ?? throw new MissingMethodException(type.FullName, "Create");

            why = null;

            return (ITextReader)create.Invoke(null, [language])!;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            why = ex.InnerException.Message;
            return null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException
            or TypeLoadException or MissingMethodException or InvalidCastException)
        {
            why = $"Windows' OCR could not be loaded ({ex.Message}). Reinstall the cueline tool.";
            return null;
        }
    }

    /// <summary>
    /// The OCR languages Windows has installed — <c>en-US</c>, <c>pl</c> — or <c>null</c> where it
    /// cannot be asked: another system, or a tool without its <c>ocr/</c> folder.
    /// </summary>
    public static IReadOnlyList<string>? Languages(string? folder = null)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            var languages = Load(folder).GetMethod("Languages", BindingFlags.Public | BindingFlags.Static)
                ?? throw new MissingMethodException(AssemblyName, "Languages");

            return (IReadOnlyList<string>)languages.Invoke(null, null)!;
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException
            or TypeLoadException or MissingMethodException or InvalidCastException or TargetInvocationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Loads the OCR assembly once, into the default context — so the <see cref="ITextReader"/> it
    /// implements is this one — with its own dependencies (the Windows SDK projection and the WinRT
    /// runtime) found in its folder.
    /// </summary>
    private static Type Load(string? folder)
    {
        lock (Gate)
        {
            if (s_reader is not null)
                return s_reader;

            var from = folder ?? Path.Combine(AppContext.BaseDirectory, Folder);
            var path = Path.Combine(from, AssemblyName + ".dll");

            if (!File.Exists(path))
                throw new FileNotFoundException($"{path} is not there", path);

            // Registered once, and reads the folder of the latest attempt: a load that failed may be tried again.
            s_from = from;

            if (!s_resolving)
            {
                AssemblyLoadContext.Default.Resolving += (context, name) =>
                {
                    var candidate = Path.Combine(s_from!, name.Name + ".dll");

                    return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
                };

                s_resolving = true;
            }

            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);

            s_reader = assembly.GetType($"{AssemblyName}.WindowsTextReader", throwOnError: true)!;

            return s_reader;
        }
    }
}
