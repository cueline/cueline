using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Cli.Commands;

internal static partial class Doctor
{
    /// <summary>What to do when a speech engine's program is not there.</summary>
    public static string EngineHint(string engine, string command) => engine switch
    {
        "piper" when command == "piper" =>
            "install Piper (pipx install piper-tts) so 'piper' is on the PATH, " +
            "or point \"engines\": { \"piper\": { \"command\": ... } } at it",
        _ => $"put '{command}' on the PATH, or point \"engines\": {{ \"{engine}\": {{ \"command\": ... }} }} at it",
    };

    /// <summary>The fix for a missing Piper where Cueline can install it, as doctor names it.</summary>
    public const string InstallPiper = "install Piper and its voices: cueline install piper";

    // The program is a zip put anywhere; its data folder, made when it first runs, is what tells it is here.
    private static bool CuelineVoiceStopped(string problem, IMachine machine)
    {
        if (!problem.StartsWith("Cueline Voice is not running", StringComparison.Ordinal))
            return false;

        var folder = CuelineVoiceEngine.DataFolder(machine.Environment);

        return folder is not null && machine.FolderExists(folder);
    }

    /// <summary>The built-in <c>windows</c> engine: Windows itself, and the voice installed in it.</summary>
    private static async Task WindowsVoiceAsync(string voice, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        if (machine.Os != HostOs.Windows)
        {
            output.WriteLine($"{"windows",-16} MISSING — {WindowsSpeechEngine.NeedsWindows}");
            fixes.Add(Fix(output, "choose another engine in \"voices\" in cueline.json, or render on Windows"));
            return;
        }

        IReadOnlyList<VoiceInfo>? installed;

        try
        {
            installed = await machine.WindowsVoicesAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            output.WriteLine($"{"windows",-16} FAILED — the installed voices could not be listed: {ex.Message}");
            fixes.Add(Fix(output, $"check the voices in {WindowsSpeechEngine.AddVoices}, then run cueline doctor again"));

            return;
        }

        if (installed is null)
            output.WriteLine($"{"windows",-16} WARNING — the installed voices could not be listed");
        else if (installed.FirstOrDefault(v => WindowsSpeechEngine.Names(voice, v)) is { } found)
            output.WriteLine($"{"windows",-16} found  {found.Id} ({found.Language})");
        else
        {
            output.WriteLine(
                $"{"windows",-16} MISSING — the voice {voice} is not installed; installed: " +
                string.Join(", ", installed.Select(v => $"{v.Id} ({v.Language})")));
            fixes.Add(Fix(output, $"add the voice in {WindowsSpeechEngine.AddVoices}, or name an installed one in cueline.json"));
        }
    }

    /// <summary>
    /// Piper by its bare name, and the voice it reads: the program Cueline installed or one on the
    /// PATH, and — for a voice written as a name — its model among the installed voices or in the
    /// project. Each missing one comes with <c>cueline install piper</c>, which doctor --fix can run,
    /// wherever there is a ready-built program for the machine.
    /// </summary>
    private static async Task<IReadOnlyList<DoctorFix>> PiperAsync(
        string voice, RenderConfig render, string root, IMachine machine, TextWriter output)
    {
        var fixes = new List<DoctorFix>();
        var home = Piper.Home(machine);
        var program = Piper.Installed(machine);
        var installable = Piper.BuildFor(machine) is not null;

        if (program is not null)
            output.WriteLine($"{"piper",-16} found  {program}  (installed by cueline)");
        else if (!await FoundAsync("piper", "speaks with 'piper'", machine, output))
        {
            fixes.Add(installable
                ? Fix(output, InstallPiper, () => Piper.InstallAsync(machine, Piper.VoicesFor(render), output), "Download Piper and its voices now (checked by SHA-256)?")
                    with { Notice = () => Piper.NoticeAsync(machine, Piper.VoicesFor(render)) }
                : Fix(output, EngineHint("piper", "piper")));

            if (!installable)
                output.WriteLine($"{FixIndent}{Piper.Manual(machine).Split('\n')[0]}");
        }

        if (!PiperTool.IsName(voice))
            return fixes;

        if (PiperTool.InProject(root, voice))
            output.WriteLine($"{"voice model",-16} {voice}  {Path.Combine(root, voice + ".onnx")}");
        else if (PiperTool.Model(home, voice) is { } model)
            output.WriteLine($"{"voice model",-16} {voice}  {model}");
        else
        {
            output.WriteLine($"{"voice model",-16} MISSING — the Piper voice {voice} is not downloaded");

            // Installing Piper brings the project's voices with it: one thing to sort out, not two.
            if (fixes.Any(f => f.Command == InstallPiper))
                output.WriteLine($"{FixIndent}{InstallPiper} brings it");
            else
                fixes.Add(Fix(output, $"cueline install piper --voice {voice}", () => Piper.InstallAsync(machine, [voice], output))
                    with { Notice = () => Piper.NoticeAsync(machine, [voice]) });
        }

        return fixes;
    }
}
