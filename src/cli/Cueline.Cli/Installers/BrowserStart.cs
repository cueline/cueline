using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

using Cueline.Cli.Mcp;

namespace Cueline.Cli.Installers;

/// <summary>Which of a project's engines <see cref="BrowserStart"/> starts.</summary>
internal enum BrowserEngine
{
    /// <summary>Cueline on Playwright .NET; the folder is the project's build.</summary>
    Playwright,

    /// <summary>Cueline on Selenium WebDriver; the folder is the project's build.</summary>
    Selenium,

    /// <summary>Playwright Test; the folder is the project's <c>playwright-core</c>.</summary>
    Node,
}

/// <summary>
/// Starts the project's browser once and closes it: files on the disk do not say it will run — inside
/// a sandbox it may die as it starts. A .NET project's browser is opened by the project's own build,
/// with the call and the default options a render's stories use, so nothing is repeated here.
/// </summary>
internal static class BrowserStart
{
    /// <summary>The hidden command this same <c>cueline</c> is started with to open a .NET project's browser.</summary>
    public const string Command = "browser-start";

    /// <summary>
    /// Selenium's limit is longer: its manager may first download the driver, and Chrome's own failure to
    /// start takes about a minute. Kept under the two minutes the MCP server gives the whole doctor.
    /// </summary>
    private static TimeSpan Limit(BrowserEngine engine) => TimeSpan.FromSeconds(engine == BrowserEngine.Selenium ? 90 : 30);

    /// <summary>What <see cref="TryAsync"/> says when the time ran out.</summary>
    public static string TimedOut(BrowserEngine engine) => $"the browser did not start within {Limit(engine).TotalSeconds:0} s";

    /// <summary>What <see cref="TryAsync"/> says when the check ended but what it said did not arrive in time.</summary>
    public static string Unread(BrowserEngine engine) => $"the {engine} browser check failed, but its error could not be read in time";

    /// <summary>
    /// <c>null</c> when the browser started, otherwise the first line of why it did not. Done in a process
    /// of its own, so that whatever it started — driver and browser — can be stopped with it, and nothing else.
    /// </summary>
    public static async Task<string?> TryAsync(BrowserEngine engine, string folder)
    {
        try
        {
            var start = StartInfo(engine, folder);

            ProgramStart.Resolve(start);

            using var process = Process.Start(start) ?? throw new Win32Exception("the browser check did not start");

            try
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();

                await process.WaitForExitAsync().WaitAsync(Limit(engine));

                if (process.ExitCode == 0)
                    return null;

                string said;

                try
                {
                    said = (await error.WaitAsync(TimeSpan.FromSeconds(5))).Trim().Split('\n')[^1].Trim();
                }
                catch (TimeoutException)
                {
                    return Unread(engine);
                }

                return said.Length > 0 ? said : $"the browser check ended with code {process.ExitCode}";
            }
            finally
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // Ended by itself in the meantime: nothing left to stop.
                }
            }
        }
        catch (TimeoutException)
        {
            return TimedOut(engine);
        }
        catch (Win32Exception ex)
        {
            return ex.Message;
        }
    }

    /// <summary>The hidden command: starts the browser of the build in <paramref name="folder"/> and closes it.</summary>
    public static async Task<int> RunAsync(string engine, string folder)
    {
        try
        {
            if (Enum.Parse<BrowserEngine>(engine) == BrowserEngine.Selenium)
                Selenium(folder);
            else
                await PlaywrightAsync(folder);

            return 0;
        }
#pragma warning disable CA1031 // Do not catch general exception types: whatever stopped the browser is the finding.
        catch (Exception ex)
        {
            var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;

            await Console.Error.WriteLineAsync(cause.Message.Split('\n')[0].Trim());

            return 1;
        }
#pragma warning restore CA1031
    }

    private static ProcessStartInfo StartInfo(BrowserEngine engine, string folder)
    {
        string file;
        IEnumerable<string> arguments;

        if (engine == BrowserEngine.Node)
        {
            // chromium.launch() with no options, as Playwright Test starts it unless its config says otherwise.
            file = "node";
            arguments =
            [
                "-e",
                "require(process.argv[1]).chromium.launch().then(b => b.close())" +
                ".catch(e => { console.error(e.message.split('\\n')[0]); process.exit(1); })",
                folder,
            ];
        }
        else
        {
            var cueline = ChildLauncher.Cueline();

            file = cueline.File;
            arguments = [.. cueline.Prefix, Command, engine.ToString(), folder];
        }

        var start = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        return start;
    }

    private static async Task PlaywrightAsync(string build)
    {
        var assembly = Load(build, "Cueline.Playwright");
        var options = assembly.GetType("Cueline.Playwright.PlaywrightOptions", throwOnError: true)!;
        var session = assembly.GetType("Cueline.Playwright.PlaywrightSession", throwOnError: true)!;

        var started = (Task)session.GetMethod("StartAsync")!.Invoke(null, [Activator.CreateInstance(options), CancellationToken.None])!;
        await started;

        await ((IAsyncDisposable)started.GetType().GetProperty("Result")!.GetValue(started)!).DisposeAsync();
    }

    private static void Selenium(string build)
    {
        PointAtSeleniumManager(build);

        var options = Load(build, "Cueline.Selenium").GetType("Cueline.Selenium.SeleniumOptions", throwOnError: true)!;

        using var driver = (IDisposable)options.GetMethod("Chrome")!.Invoke(null, [Activator.CreateInstance(options)])!;
    }

    /// <summary>
    /// Selenium looks for its manager beside the running program, which here is the tool and not the
    /// project's build. It is named in the variable Selenium reads, unless somebody has already set it.
    /// </summary>
    private static void PointAtSeleniumManager(string build)
    {
        const string variable = "SE_MANAGER_PATH";

        var (platform, file) = OperatingSystem.IsWindows() ? ("win", "selenium-manager.exe")
            : OperatingSystem.IsMacOS() ? ("osx", "selenium-manager")
            : (RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64", "selenium-manager");

        var manager = Path.Combine(build, "runtimes", platform, "native", file);

        if (Environment.GetEnvironmentVariable(variable) is null && File.Exists(manager))
            Environment.SetEnvironmentVariable(variable, manager);
    }

    /// <summary>The project's copy of <paramref name="name"/>, with the libraries built beside it rather than the tool's.</summary>
    private static Assembly Load(string build, string name)
    {
        var path = Path.Combine(build, name + ".dll");

        return new BuildContext(new AssemblyDependencyResolver(path)).LoadFromAssemblyPath(path);
    }

    private sealed class BuildContext(AssemblyDependencyResolver resolver) : AssemblyLoadContext
    {
        protected override Assembly? Load(AssemblyName name)
            => resolver.ResolveAssemblyToPath(name) is { } found ? LoadFromAssemblyPath(found) : null;
    }
}
