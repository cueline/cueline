using Cueline.Cli.Installers;

namespace Cueline.Cli.Commands;

internal static partial class Doctor
{
    /// <summary>
    /// Where a desktop story places its window by default, and how far the window overhangs the
    /// picture on every side — <c>DesktopOptions.Left</c>, <c>Top</c> and the session's margin.
    /// </summary>
    internal const int DesktopLeft = 40, DesktopTop = 40, DesktopMargin = 8;

    /// <summary>
    /// What can spoil a desktop recording on this machine, before one starts — one line each, ready
    /// to print: Do Not Disturb, programs that pop notifications, other screen recorders, and whether
    /// the picture fits on the display it is recorded on.
    /// <para>
    /// Warnings, never fixes: none of it stops a browser film, and every one of them is a moment's
    /// work for the person at the machine and none for Cueline. A state Windows does not reveal is
    /// said to be unknown, not guessed.
    /// </para>
    /// </summary>
    /// <param name="readiness">What the machine said, or <c>null</c> where there is no Windows desktop.</param>
    /// <param name="pictureWidth">The recorded picture's width, in physical pixels.</param>
    /// <param name="pictureHeight">Its height.</param>
    public static IReadOnlyList<string> BeforeDesktopRecording(DesktopReadiness? readiness, int pictureWidth, int pictureHeight)
    {
        if (readiness is null)
            return ["desktop          not checked — recording a desktop application needs Windows"];

        var lines = new List<string> { "desktop          before recording a Windows application:" };
        var quiet = readiness.DoNotDisturb == true || readiness.NotificationsOff == true;

        lines.Add(readiness.DoNotDisturb switch
        {
            null when readiness.DoNotDisturbBlocked => $"do not disturb   {ReadBlocked}",
            true => "do not disturb   on — notifications will not pop up over the recording",
            false when readiness.NotificationsOff == true => "do not disturb   off, but notifications are switched off altogether — none will pop up",
            false => "do not disturb   WARNING — off: a notification can pop up over the recording. Turn it on (Win+N) before recording",
            null => "do not disturb   unknown — Windows did not say; check the bell at the right of the taskbar before recording",
        });

        if (readiness.Notifiers.Count > 0)
        {
            lines.Add(quiet
                ? $"notifiers        {string.Join(", ", readiness.Notifiers)} — their Windows notifications wait while Do Not Disturb is on; a pop-up window of their own can still come up, and the frame guard catches it"
                : $"notifiers        WARNING — {string.Join(", ", readiness.Notifiers)} running: their messages pop up over whatever is on screen");
        }

        if (readiness.NotificationsBlocked)
            lines.Add($"notifications    {ReadBlocked}");

        lines.Add(readiness.Recorders.Count == 0
            ? readiness.ProgramsBlocked
                ? "recorders        WARNING — unknown: listing running programs was blocked"
                : "recorders        no other screen recorder running"
            : $"recorders        WARNING — {string.Join(", ", readiness.Recorders)} running: a second recorder costs frames, and one that draws a border or its own cursor draws it into the film. Close it unless it is idle");

        if (readiness.GameBarBlocked)
            lines.Add($"game bar         {ReadBlocked}");

        if (readiness.GameBarRecording == true)
            lines.Add("game bar         WARNING — Xbox Game Bar keeps recording in the background (Settings › Gaming › Captures); it costs frames while a film is recorded");

        foreach (var display in readiness.Displays.OrderByDescending(d => d.Primary))
        {
            var scale = display.ScalePercent is { } percent ? $" at {percent} %" : string.Empty;

            lines.Add($"display          {display.Width}x{display.Height}{scale}{(display.Primary ? " (primary)" : string.Empty)}");
        }

        if (readiness.Displays.FirstOrDefault(d => d.Primary) is { } primary)
        {
            // Whether the picture fits, in physical pixels: Cueline places, measures and records in
            // them. The scale itself is said on its own, and only for a desktop story: see DisplayScale.
            // Against the part the taskbar leaves free: the taskbar is always on top, so a picture
            // that reaches it has the taskbar in it, and the frame guard stops the take.
            var needWidth = DesktopLeft + pictureWidth + (2 * DesktopMargin);
            var needHeight = DesktopTop + pictureHeight + (2 * DesktopMargin);
            var freeWidth = primary.WorkWidth ?? primary.Width;
            var freeHeight = primary.WorkHeight ?? primary.Height;

            lines.Add(needWidth <= freeWidth && needHeight <= freeHeight
                ? $"picture          {pictureWidth}x{pictureHeight} fits on the primary display"
                : $"picture          WARNING — {pictureWidth}x{pictureHeight}, placed at ({DesktopLeft}, {DesktopTop}), needs {needWidth}x{needHeight} " +
                  $"of the {freeWidth}x{freeHeight} the taskbar leaves free on the primary display: set \"capture\": {{ \"zoom\": ... }} in cueline.json, or a smaller capture");
        }

        return lines;
    }

    /// <summary>What doctor and render name as the fix for a display not at 100 %.</summary>
    public const string FixScale =
        "set the primary display's scale to 100 % (Settings › System › Display › Scale) and render again, " +
        "or record in Windows Sandbox, which has its own desktop: cueline render --isolated";

    /// <summary>
    /// The scale of the display a desktop story records on — the primary one, where its window is
    /// placed — or <c>null</c> when there is no Windows desktop or Windows did not say.
    /// </summary>
    public static int? RecordingScale(DesktopReadiness? readiness)
        => readiness?.Displays.FirstOrDefault(d => d.Primary)?.ScalePercent;

    /// <summary>
    /// What is wrong with the display a desktop story records on, or <c>null</c> when nothing is: a
    /// scale other than 100 %. Not the film's size: Cueline.Desktop works in physical pixels (per-monitor
    /// DPI awareness), sizes the window and has ffmpeg record a rectangle of exactly the capture's width
    /// and height, so every take is that many pixels at any scale. What the scale changes is how large
    /// the application draws itself inside that rectangle — the same film at 150 % shows larger
    /// controls and less of the window than at 100 %. A scale Windows did not say is not a problem:
    /// nothing is guessed.
    /// </summary>
    public static string? ScaleProblem(DesktopReadiness? readiness)
        => RecordingScale(readiness) is { } scale && scale != 100
            ? $"the primary display, where a desktop story records, is scaled to {scale} %: the film keeps the capture's size in pixels, " +
              "but the application draws itself at that scale inside it, larger than in a film recorded at 100 %"
            : null;

    /// <summary>
    /// The line doctor prints about the display's scale, and whether it is a problem: only for a
    /// project that films a desktop application, and never when it records in Windows Sandbox
    /// (<c>"isolation": "sandbox"</c>), whose desktop is its own. A browser story is not affected.
    /// </summary>
    /// <param name="readiness">What the machine said.</param>
    /// <param name="desktop">Whether the project films a desktop application.</param>
    /// <param name="isolated">Whether the project records in Windows Sandbox.</param>
    public static (string Line, bool Problem) DisplayScale(DesktopReadiness readiness, bool desktop, bool isolated)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        var scale = RecordingScale(readiness);

        if (scale is null)
            return ("scale            unknown — Windows did not say the primary display's scale; a desktop story records at 100 %", false);

        if (scale == 100)
            return ("scale            100 % on the primary display — as a desktop story records", false);

        if (!desktop)
            return ($"scale            {scale} % on the primary display — a browser story does not mind; a desktop story would need 100 % (or --isolated)", false);

        if (isolated)
            return ($"scale            {scale} % on the primary display — not used: the project records in Windows Sandbox, which has its own desktop", false);

        return ($"scale            PROBLEM — {ScaleProblem(readiness)}", true);
    }

    /// <summary>
    /// Whether the project at <paramref name="root"/> films a desktop application: its project file
    /// names Cueline.Desktop, or a build of it carries <c>Cueline.Desktop.dll</c>.
    /// </summary>
    public static bool FilmsDesktop(string root)
    {
        if (Browsers.IsDesktop(root))
            return true;

        var bin = Path.Combine(root, "bin");

        return Directory.Exists(bin)
            && Directory.EnumerateDirectories(bin)
                .SelectMany(Directory.EnumerateDirectories)
                .Any(folder => File.Exists(Path.Combine(folder, "Cueline.Desktop.dll")));
    }

    /// <summary>
    /// Whether <c>cueline scan</c> can read a film here, as one line: the OCR languages Windows has, a
    /// warning when it has none, or that this system has no OCR. Never a fix — the scan is opt-in,
    /// and a film comes out without it.
    /// </summary>
    public static string Ocr(HostOs os, IReadOnlyList<string>? languages, string? mode)
    {
        var chosen = mode?.Trim().ToLowerInvariant();
        var asked = chosen is Scan.Warn or Scan.Fail ? $" — \"encoding.secretScan.mode\" is \"{chosen}\", so it is skipped after each render" : string.Empty;

        return (os, languages) switch
        {
            (not HostOs.Windows, _) => $"ocr              not available on this OS: cueline scan reads frames with Windows' built-in OCR{asked}",
            (_, null) => "ocr              not checked — the tool's ocr/ folder is missing; reinstall cueline to use cueline scan",
            (_, { Count: 0 }) => "ocr              WARNING — Windows has no OCR language installed, so cueline scan cannot read: add one in Settings › Time & language › Language & region (a language's options › Optical character recognition)",
            _ => $"ocr              Windows OCR reads {string.Join(", ", languages)} (cueline scan)",
        };
    }

    /// <summary>
    /// What recording in Windows Sandbox (<c>cueline render --isolated</c>) needs, one line each: an
    /// edition that has it, the feature switched on, virtualization, and which way Cueline will start
    /// it.
    /// <para>
    /// Warnings, never fixes — and never done for the person: switching a Windows feature on needs an
    /// administrator and a restart, so doctor prints the command and leaves it there. A warning is
    /// marked only when the project asks for isolation (<c>"isolation": "sandbox"</c>); otherwise it
    /// is information about an option.
    /// </para>
    /// </summary>
    /// <param name="readiness">What the machine said, or <c>null</c> where there is no Windows.</param>
    /// <param name="isolation">The project's <c>"isolation"</c>.</param>
    public static IReadOnlyList<string> BeforeIsolatedRecording(Sandbox.SandboxReadiness? readiness, string? isolation)
    {
        if (readiness is null)
            return ["isolated         not checked — recording in Windows Sandbox needs Windows"];

        var asked = string.Equals(isolation, Artifacts.SandboxEntry.IsolationSandbox, StringComparison.OrdinalIgnoreCase);
        var problem = asked ? "WARNING — " : string.Empty;
        var lines = new List<string>
        {
            asked
                ? "isolated         the project records in Windows Sandbox (\"isolation\": \"sandbox\"):"
                : "isolated         recording in Windows Sandbox, for cueline render --isolated:",
            readiness.EditionSupported switch
            {
                null when readiness.EditionBlocked => $"edition          {ReadBlocked}",
                true => $"edition          {readiness.Edition} — has Windows Sandbox",
                false => $"edition          {problem}{readiness.Edition} — Windows Home has no Windows Sandbox; Pro, Enterprise or Education does",
                null => $"edition          {readiness.Edition ?? "unknown"} — Windows Sandbox needs Pro, Enterprise or Education",
            },
            readiness.Feature switch
            {
                Sandbox.SandboxFeature.Enabled => "sandbox feature  on",
                Sandbox.SandboxFeature.Disabled =>
                    $"sandbox feature  {problem}off — to switch it on, run in PowerShell as administrator, then restart: {Sandbox.WindowsSandboxProbe.EnableCommand}",
                Sandbox.SandboxFeature.Absent => $"sandbox feature  {problem}not offered by this Windows",
                _ => "sandbox feature  unknown — Windows did not say; look for Windows Sandbox in 'Turn Windows features on or off'",
            },
            readiness.Virtualization switch
            {
                true => "virtualization   on",
                false => $"virtualization   {problem}off — switch it on in the firmware (BIOS/UEFI) settings; in a virtual machine, nested virtualization",
                null => "virtualization   unknown — Windows did not say",
            },
            readiness switch
            {
                { Wsb: { } wsb } => $"wsb              {wsb} — commands run in the Sandbox and the Sandbox is closed after the recording",
                { Classic: { } classic } => $"wsb              not found (Windows 11 24H2 brings it) — {Path.GetFileName(classic)} and a logon command are used; the Sandbox closes itself when done",
                _ => $"wsb              {problem}neither wsb nor WindowsSandbox.exe found — the feature is off or not installed",
            }
        };

        return lines;
    }
}
