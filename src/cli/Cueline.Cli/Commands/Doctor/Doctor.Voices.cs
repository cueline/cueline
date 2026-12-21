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
                fixes.Add(Fix(output, $"cueline install piper --voice {voice}", () => Piper.InstallAsync(machine, [voice], output)));
        }

        return fixes;
    }
}
