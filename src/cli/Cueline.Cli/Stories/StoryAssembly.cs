using System.Reflection;
using System.Runtime.Loader;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// Opens a built test assembly and finds the stories in it.
/// <para>
/// Loading someone else's assembly has one trap worth naming. The stories inside it were compiled
/// against <c>Cueline</c> and <c>Cueline.Playwright</c>, and so was this program — but a type is only the same type if it comes
/// from the same loaded assembly. Left alone, the steps a story returns would be instances of
/// a second, identical-looking <c>Step</c>, and every check against ours would fail in a way that
/// reads like nonsense. So anything beginning with <c>Cueline</c> is deliberately resolved to the
/// copy already running here.
/// </para>
/// </summary>
internal sealed class StoryAssembly
{
    private readonly Assembly _assembly;

    private StoryAssembly(Assembly assembly) => _assembly = assembly;

    /// <summary>Opens a built assembly.</summary>
    public static StoryAssembly Open(string path)
    {
        var full = Path.GetFullPath(path);

        if (!File.Exists(full))
            throw new RenderException(
                $"There is no assembly at '{full}'. Build the project that holds your stories first, " +
                "then point at the .dll under its bin folder.");

        var context = new StoryLoadContext(full);

        try
        {
            return new StoryAssembly(context.LoadFromAssemblyPath(full));
        }
        catch (Exception ex)
        {
            throw new RenderException($"'{full}' could not be loaded: {ex.Message}", ex);
        }
    }

    /// <summary>Every story in the assembly, by the identifier it publishes under.</summary>
    /// <param name="config">
    /// The project's settings, to fill in the defaults <c>"meta"</c> declares for each story's line —
    /// see <see cref="StoryReader.Read(Type, ProjectConfig)"/> — or <c>null</c> for the stories as written.
    /// </param>
    public IReadOnlyDictionary<string, FoundStory> Stories(ProjectConfig? config = null)
    {
        var found = new Dictionary<string, FoundStory>(StringComparer.Ordinal);

        foreach (var type in Types())
        {
            RequirePublic(type);

            var story = config is null ? StoryReader.Read(type) : StoryReader.Read(type, config);

            if (found.TryGetValue(story.Slug, out var other))
                throw new RenderException(
                    $"'{type.FullName}' and '{other.Type.FullName}' both publish as '{story.Slug}'. " +
                    "Give one of them [CuelineStory(Slug = \"...\")], or the second film would " +
                    "overwrite the first.");

            found[story.Slug] = new FoundStory(type, story);
        }

        return found;
    }

    /// <summary>
    /// Refuses a story class the test frameworks will not run.
    /// <para>
    /// xUnit, NUnit and MSTest look for tests in public classes only. An <c>internal</c> story — or a
    /// public one nested in a class that is not — reads perfectly well here, so it would be listed and
    /// asked for by name, and the test runner would then run nothing and report success. Said here,
    /// by name, instead.
    /// </para>
    /// </summary>
    public static void RequirePublic(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (!type.IsVisible)
            throw new RenderException(
                $"'{type.FullName}' tells a story but is not public, so no test framework will run it. " +
                "Make the class public (and any class it is nested in).");
    }

    private IEnumerable<Type> Types()
    {
        Type[] types;

        try
        {
            types = _assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            // A test assembly usually references more than Cueline, and some of it may be missing.
            // The types that did load are still worth reading.
            types = [.. ex.Types.OfType<Type>()];

            // ...but say what did not, or an assembly whose stories all failed to load reads as an
            // assembly with no stories in it, and that sends people looking in the wrong place.
            var reasons = ex.LoaderExceptions
                .OfType<Exception>()
                .Select(e => e.Message)
                .Distinct(StringComparer.Ordinal)
                .Take(3);

            foreach (var reason in reasons)
                Console.Error.WriteLine($"warning  some types could not be loaded: {reason}");
        }

        return types.Where(t => t is { IsAbstract: false, IsInterface: false } && StoryReader.Describes(t));
    }

    /// <summary>
    /// The Playwright a story's assembly asks for, answered with this program's own — whatever
    /// version was asked for — or <c>null</c> when the name is not Playwright's.
    /// <para>
    /// Cueline's own signatures mention Playwright: a story that hands <c>InsetSource.Element</c>
    /// a <c>Func&lt;ILocator&gt;</c> while it is read calls into this program's Cueline with the
    /// story's <c>ILocator</c>. Two Playwrights loaded side by side make two <c>ILocator</c>s, and the
    /// method that is plainly there is reported as missing. So there is only ever one: ours. Reading
    /// a story touches no page, so a project on a newer Playwright loses nothing by it — but it is
    /// said, because the recording itself runs on the project's own version.
    /// </para>
    /// </summary>
    /// <param name="requested">What the story's assembly asked for.</param>
    /// <param name="warning">A sentence about a version mismatch, or <c>null</c>.</param>
    public static Assembly? SharedPlaywright(AssemblyName requested, out string? warning)
    {
        ArgumentNullException.ThrowIfNull(requested);

        warning = null;

        if (requested.Name != "Microsoft.Playwright")
            return null;

        var ours = typeof(Microsoft.Playwright.IPage).Assembly;
        var version = ours.GetName().Version;

        if (requested.Version is { } asked && version is not null && asked != version)
            warning =
                $"The stories were built against Microsoft.Playwright {asked} and this cueline carries {version}. " +
                "Reading them uses the tool's copy, which is enough for that; the recording runs on the project's " +
                "own. Keep the two close — upgrade the tool with the packages.";

        return ours;
    }

    private sealed class StoryLoadContext(string path) : AssemblyLoadContext(isCollectible: false)
    {
        private readonly AssemblyDependencyResolver resolver = new(path);

        // A story built for the Windows desktop (net10.0-windows: WPF, WinForms, UI Automation) is read
        // with the desktop runtime's assemblies from the .NET installation — see WindowsDesktopRuntime.
        private readonly Lazy<string?> desktop = new(() => Desktop(path));

        private readonly Lazy<IReadOnlyDictionary<string, string>> platform = new(WindowsDesktopRuntime.PlatformAssemblies);

        private bool warned;

        protected override Assembly? Load(AssemblyName name)
        {
            // Shared types have to be the same types — see the note on the class — but only for the
            // pieces this program actually carries. A Cueline package it does not reference, such as
            // an adapter for a test framework, has to be loaded from beside the story like anything
            // else. Handing those to the default context instead fails quietly: the adapter does not
            // load, the story class that inherits from it does not load either, and the assembly
            // reports no stories at all.
            if (SharedPlaywright(name, out var warning) is { } playwright)
            {
                if (warning is not null && !warned)
                {
                    warned = true;
                    Console.Error.WriteLine($"WARNING: {warning}");
                }

                return playwright;
            }

            if (name.Name?.StartsWith("Cueline", StringComparison.Ordinal) == true)
            {
                try
                {
                    return Default.LoadFromAssemblyName(name);
                }
                catch (FileNotFoundException)
                {
                    // Not one of ours after all. Fall through and load it from the story's folder.
                }
            }

            var found = resolver.ResolveAssemblyToPath(name);

            if (found is not null)
                return LoadFromAssemblyPath(found);

            // What this program's own runtime has comes from it, unless it is older than asked for (WindowsBase).
            return desktop.Value is { } folder && WindowsDesktopRuntime.Resolve(name, folder, platform.Value) is { } candidate
                ? LoadFromAssemblyPath(candidate)
                : null;
        }

        /// <summary>
        /// The folder of the desktop runtime the story assembly asks for, or <c>null</c> when it asks for
        /// none — and a warning when it asks for one this machine's .NET does not have.
        /// </summary>
        private static string? Desktop(string path)
        {
            if (WindowsDesktopRuntime.Requested(path) is not { } requested)
                return null;

            if (WindowsDesktopRuntime.DotnetRoot() is { } root && WindowsDesktopRuntime.Folder(root, requested) is { } folder)
                return folder;

            Console.Error.WriteLine(
                $"warning  the stories are built for {WindowsDesktopRuntime.Name} {requested}, which this machine's .NET does not have; " +
                "a story that names a WPF, WinForms or UI Automation type may not be listed. Install the .NET Desktop Runtime.");

            return null;
        }
    }
}
