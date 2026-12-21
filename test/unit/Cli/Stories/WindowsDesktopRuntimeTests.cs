using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>
/// Reading a story assembly built for the Windows desktop (<c>net10.0-windows</c>): which desktop
/// runtime it asks for, and where that runtime's assemblies are in the .NET installation.
/// </summary>
public sealed class WindowsDesktopRuntimeTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public WindowsDesktopRuntimeTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: the cueline tool runs on Microsoft.NETCore.App alone, so a story assembly built for
    /// net10.0-windows could not load WindowsBase or UIAutomationClient, and a story class naming such a
    /// type vanished from the list. Whether the assembly needs the desktop runtime — and which version —
    /// is read from its runtimeconfig.json, in each of the forms the SDK writes it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_desktop_runtime_a_story_assembly_asks_for_is_read_from_its_runtimeconfig()
    {
        Assert.Equal(new Version(10, 0, 0), WindowsDesktopRuntime.Requested(Assembly("frameworks", """
            { "runtimeOptions": { "tfm": "net10.0", "frameworks": [
              { "name": "Microsoft.NETCore.App", "version": "10.0.0" },
              { "name": "Microsoft.WindowsDesktop.App", "version": "10.0.0" } ] } }
            """)));
        Assert.Equal(new Version(8, 0, 0), WindowsDesktopRuntime.Requested(Assembly("framework", """
            { "runtimeOptions": { "framework": { "name": "Microsoft.WindowsDesktop.App", "version": "8.0.0-rc.2" } } }
            """)));
        Assert.Equal(new Version(9, 0, 1), WindowsDesktopRuntime.Requested(Assembly("included", """
            { "runtimeOptions": { "includedFrameworks": [ { "name": "Microsoft.WindowsDesktop.App", "version": "9.0.1" } ] } }
            """)));

        Assert.Null(WindowsDesktopRuntime.Requested(Assembly("console", """
            { "runtimeOptions": { "framework": { "name": "Microsoft.NETCore.App", "version": "10.0.0" } } }
            """)));
        Assert.Null(WindowsDesktopRuntime.Requested(Assembly("broken", "{ not json")));
        Assert.Null(WindowsDesktopRuntime.Requested(Path.Combine(root, "none.dll")));
    }

    /// <summary>
    /// Why: the desktop runtime's assemblies are taken from the .NET installation the tool runs on,
    /// from shared\Microsoft.WindowsDesktop.App — the newest version of the major the story was built
    /// for, else the newest there is, and nothing when the installation has none (said as a warning,
    /// never a failure, because reading most stories needs none of it).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_desktop_runtime_is_found_by_major_version_in_the_dotnet_installation()
    {
        var dotnet = Path.Combine(root, "dotnet");
        var shared = Path.Combine(dotnet, "shared", WindowsDesktopRuntime.Name);

        Assert.Null(WindowsDesktopRuntime.Folder(dotnet, new Version(10, 0)));

        foreach (var version in new[] { "8.0.26", "8.0.3", "9.0.15", "10.0.2", "10.0.0-preview.7", "not-a-version" })
            Directory.CreateDirectory(Path.Combine(shared, version));

        Assert.Equal(Path.Combine(shared, "10.0.2"), WindowsDesktopRuntime.Folder(dotnet, new Version(10, 0, 0)));
        Assert.Equal(Path.Combine(shared, "8.0.26"), WindowsDesktopRuntime.Folder(dotnet, new Version(8, 0, 0)));
        Assert.Equal(Path.Combine(shared, "10.0.2"), WindowsDesktopRuntime.Folder(dotnet, new Version(11, 0)));

        // Only what the desktop runtime's folder holds is taken from it; what the tool's own runtime
        // has, at least at the version asked for, stays the tool's.
        var folder = Path.Combine(shared, "10.0.2");
        var platform = WindowsDesktopRuntime.PlatformAssemblies();
        var runtime = typeof(object).Assembly.GetName();

        File.WriteAllText(Path.Combine(folder, "UIAutomationClient.dll"), "MZ");
        File.WriteAllText(Path.Combine(folder, runtime.Name + ".dll"), "MZ");

        Assert.Contains(runtime.Name!, platform);
        Assert.Equal(Path.Combine(folder, "UIAutomationClient.dll"), WindowsDesktopRuntime.Resolve(new System.Reflection.AssemblyName("UIAutomationClient, Version=10.0.0.0"), folder, platform));
        Assert.Null(WindowsDesktopRuntime.Resolve(runtime, folder, platform));
        Assert.Null(WindowsDesktopRuntime.Resolve(new System.Reflection.AssemblyName("PresentationCore"), folder, platform));
    }

    /// <summary>
    /// Why: on a machine with the .NET Desktop Runtime, the installation the tool runs on is found and
    /// holds WindowsBase and UIAutomationClient for the version the stories ask for — the assemblies
    /// whose absence made desktop stories vanish.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void On_this_machine_the_desktop_runtime_holds_the_assemblies_desktop_stories_need()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("The Windows desktop runtime exists only on Windows.");

        var dotnet = WindowsDesktopRuntime.DotnetRoot();
        var folder = dotnet is null ? null : WindowsDesktopRuntime.Folder(dotnet, new Version(Environment.Version.Major, 0));

        if (folder is null)
            Assert.Skip("This machine's .NET has no Microsoft.WindowsDesktop.App.");

        Assert.True(File.Exists(Path.Combine(folder, "WindowsBase.dll")));
        Assert.True(File.Exists(Path.Combine(folder, "UIAutomationClient.dll")));

        // Microsoft.NETCore.App has a WindowsBase facade of its own, older than WPF's: the real one wins.
        var platform = WindowsDesktopRuntime.PlatformAssemblies();
        var wpf = System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(folder, "WindowsBase.dll"));

        Assert.Equal(Path.Combine(folder, "WindowsBase.dll"), WindowsDesktopRuntime.Resolve(wpf, folder, platform));
        Assert.Equal(Path.Combine(folder, "UIAutomationClient.dll"), WindowsDesktopRuntime.Resolve(new System.Reflection.AssemblyName("UIAutomationClient"), folder, platform));
        Assert.Null(WindowsDesktopRuntime.Resolve(typeof(object).Assembly.GetName(), folder, platform));
    }

    private string Assembly(string name, string runtimeConfig)
    {
        var dll = Path.Combine(root, name + ".dll");

        File.WriteAllText(Path.ChangeExtension(dll, ".runtimeconfig.json"), runtimeConfig);

        return dll;
    }
}
