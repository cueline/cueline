using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Makes a film, start to finish: says the story, records it against the speech, and cuts the
/// result.
/// <para>
/// One command because the three steps are not three decisions — they are one thing with an order
/// that must not vary. Speech has to exist before the recording, or the picture has nothing to wait
/// for; the recording has to exist before the cut, or there is nothing to cut.
/// </para>
/// </summary>
internal static partial class Render
{
    /// <summary>
    /// Makes the film — or, with <see cref="RenderOptions.FramesOnly"/>, only the written guide — and the
    /// documentation exports asked for. With <see cref="RenderOptions.Isolated"/>, or
    /// <c>"isolation": "sandbox"</c> in <c>cueline.json</c>, it measures and records inside Windows Sandbox
    /// while the narration and the cut stay on this machine: see <see cref="Isolated"/>.
    /// </summary>
    /// <param name="assemblyPath">The built test assembly.</param>
    /// <param name="slug">The story.</param>
    /// <param name="options">What the film is asked for.</param>
    public static async Task<int> RunAsync(string assemblyPath, string slug, RenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        RequireStoryName(slug);

        var workspace = Workspace.For(assemblyPath);

        // Found before anything runs, so a misspelt slug is said at once.
        workspace.Story(slug);

        return await RenderQueue.RememberAsync(
            workspace,
            slug,
            () => RunAsync(
                workspace, slug, options.Language, options.Silent, options.Measure, options.FramesOnly, options.Flavours,
                options.Isolated, options.Formats, options.Variant, new RealMachine(), options.Strict));
    }

    /// <summary>
    /// Makes the film of a story played through <c>"test.command"</c> — written in any language, with
    /// no assembly and no .NET SDK. See <see cref="ContractRunner"/>.
    /// </summary>
    /// <param name="from">Where the command was run: the project is found by walking up from here.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">One language instead of every one.</param>
    /// <param name="silent">Skip the narration.</param>
    /// <param name="measure">Time the actions first.</param>
    /// <param name="framesOnly">Photograph the steps and write the guide, with no narration, recording or cut.</param>
    /// <param name="exports">Documentation sites to export the guide for: see <see cref="Guide.ExportFlavours"/>.</param>
    /// <param name="isolated">Asked for Windows Sandbox, which plays only a .NET assembly: refused with a reason.</param>
    /// <param name="formats">The versions for feeds, overriding <c>"encoding.formats"</c>: see <see cref="Cut.FormatsFor"/>.</param>
    /// <param name="variant">The variant to cut (<c>"variants"</c> in cueline.json), or <c>null</c> for the film itself.</param>
    /// <param name="strict">A film that does not run smoothly fails instead of being kept with a warning: <c>--strict</c>.</param>
    public static async Task<int> RunContractAsync(
        string from,
        string slug,
        Language? language,
        bool silent,
        bool measure,
        bool framesOnly,
        IReadOnlyList<string> exports,
        bool isolated = false,
        string? formats = null,
        string? variant = null,
        bool strict = false)
    {
        RequireStoryName(slug);

        var flavours = Guide.Flavours(exports);

        var workspace = Workspace.ForProject(from);

        return await RenderQueue.RememberAsync(
            workspace, slug, () => RunAsync(workspace, slug, language, silent, measure, framesOnly, flavours, isolated, formats, variant, new RealMachine(), strict));
    }

    /// <summary>Makes the film in <paramref name="workspace"/>, on <paramref name="machine"/>.</summary>
    internal static Task<int> RunAsync(
        Workspace workspace,
        string slug,
        Language? language,
        bool silent,
        bool measure,
        bool framesOnly,
        IReadOnlyList<string> flavours,
        bool isolated,
        string? formats,
        string? variant,
        IMachine machine,
        bool strict = false)
        => RunAsync(workspace, slug, language, silent, measure, framesOnly, flavours, isolated, formats, variant, machine, prechecked: false, CancellationToken.None, strict);

    /// <summary>
    /// Makes the film as above — in a queue, which has checked the machine once for all its films
    /// (<paramref name="prechecked"/>), and ends the film's test run when <paramref name="cancel"/> fires.
    /// </summary>
    internal static async Task<int> RunAsync(
        Workspace workspace,
        string slug,
        Language? language,
        bool silent,
        bool measure,
        bool framesOnly,
        IReadOnlyList<string> flavours,
        bool isolated,
        string? formats,
        string? variant,
        IMachine machine,
        bool prechecked,
        CancellationToken cancel,
        bool strict = false)
    {
        RequireStoryName(slug);

        if (!prechecked)
            isolated = await CheckAsync(workspace, language, silent, framesOnly, isolated, formats, variant, machine);

        Console.WriteLine($"{slug}  in  {workspace.Root}{(isolated ? "  (recorded in Windows Sandbox)" : string.Empty)}");

        if (framesOnly)
        {
            await FramesAsync(workspace, slug, language, flavours, cancel);

            return 0;
        }

        // A variant is another cut of the same recording: cut from the one there is, and recorded only
        // when there is none yet. Only the variant is made — the film itself stays as it was.
        if (variant is not null && Cut.HasRecording(workspace, slug, language))
        {
            Console.WriteLine($"recording  kept: variant \"{variant}\" is cut from the recording there is");

            await Cut.CutAsync(workspace, slug, language, flavours, formats, variant, strict, cancel);

            return 0;
        }

        await SayAsync(workspace, slug, silent, cancel);

        cancel.ThrowIfCancellationRequested();

        var story = Played.For(workspace, slug);

        if (isolated)
        {
            Console.WriteLine($"recording  {story.Name}  in Windows Sandbox");

            await Isolated.RecordAsync(workspace, story.Found!, language, measure, machine, Console.Out);
        }
        else
        {
            await RecordHereAsync(workspace, story, language, measure, cancel);
        }

        cancel.ThrowIfCancellationRequested();

        await Cut.CutAsync(workspace, slug, language, flavours, formats, variant, strict, cancel);

        // Last, once the film is out: everything this run used has been marked as used by then. A
        // queue prunes once, after its last film.
        if (!prechecked)
            Speak.Prune(workspace);

        return 0;
    }

    /// <summary>
    /// Everything a run checks before a word is said: the formats and the variant (misspelt, they stop
    /// it now), whether it records in Windows Sandbox and whether this machine can, and what doctor
    /// would say is missing. A queue checks once, for all its films.
    /// </summary>
    /// <returns>Whether the run records in Windows Sandbox.</returns>
    internal static async Task<bool> CheckAsync(
        Workspace workspace, Language? language, bool silent, bool framesOnly, bool isolated, string? formats, string? variant, IMachine machine)
    {
        // Read now, so a misspelt format or variant stops the run before anything is said or recorded.
        var socials = Cut.FormatsFor(variant is null ? workspace.Config : workspace.ConfigFor(new ConfigScope(Variant: variant)), formats);

        // Checked before the narration too: a Sandbox asked for in vain is found out before paying for speech.
        isolated = IsIsolated(isolated, workspace.Config.Isolation, framesOnly);

        if (isolated)
        {
            // The Sandbox plays a .NET test assembly; a story in any other language has its own command.
            if (workspace.IsContract)
                throw new RenderException(
                    "Recording in Windows Sandbox plays a .NET test assembly, and this story is played through " +
                    "\"test.command\". Leave out --isolated, or set \"isolation\": \"none\" in cueline.json.");

            Isolated.EnsurePossible(workspace, machine);
        }

        // What doctor would say is missing, said before paying for speech: a film that cannot be cut is not started.
        await Precheck.EnsureAsync(
            workspace, machine, new Precheck.Run(framesOnly, silent, language, socials.Count > 0) { Isolated = isolated }, Console.Out);

        return isolated;
    }

    /// <summary>The narration of one film — or, <paramref name="silent"/>, only the story read — as a render says it before recording.</summary>
    internal static async Task SayAsync(Workspace workspace, string slug, bool silent, CancellationToken cancel = default)
    {
        if (silent)
        {
            await Speak.ReadWithinAsync(workspace, slug, cancel);

            Console.WriteLine("narration  skipped");
        }
        else
        {
            Speak.Report(await Speak.SpeakWithinAsync(workspace, slug, cancel));
        }
    }

    /// <summary>
    /// Whether this run records in Windows Sandbox: asked for on the command line or in
    /// <c>cueline.json</c>. A frames-only run is never isolated: it is quick, in a browser, and films
    /// nothing a Sandbox would keep out of the frame.
    /// </summary>
    /// <exception cref="RenderException"><c>"isolation"</c> says something else than <c>"none"</c> or <c>"sandbox"</c>, or <c>--isolated</c> came with <c>--frames-only</c>.</exception>
    internal static bool IsIsolated(bool asked, string? configured, bool framesOnly)
    {
        var fromConfig = configured switch
        {
            null => false,
            _ when configured.Equals(Artifacts.SandboxEntry.IsolationNone, StringComparison.OrdinalIgnoreCase) => false,
            _ when configured.Equals(Artifacts.SandboxEntry.IsolationSandbox, StringComparison.OrdinalIgnoreCase) => true,
            _ => throw new RenderException(
                $"\"isolation\" is \"{configured}\" in cueline.json. Say \"none\" to record on this desktop, or \"sandbox\" to record in Windows Sandbox."),
        };

        if (asked && framesOnly)
            throw new RenderException("--isolated records the film in Windows Sandbox, and --frames-only makes no film. Use one of them.");

        return !framesOnly && (asked || fromConfig);
    }

    /// <summary>
    /// Refuses a story name that is not one: it becomes a folder under the project's work folder, and
    /// one that climbs out of it is the person's mistake, said as such — not a fault in Cueline.
    /// </summary>
    private static void RequireStoryName(string slug)
    {
        if (!ProjectPaths.IsOneFolder(slug))
        {
            throw new RenderException(
                $"'{slug}' is not a story's name. A story is named by its slug, one word such as "
                + "'how-to-add-a-customer', with no '/', '\\' or '..'; 'cueline stories' lists them.");
        }
    }
}
