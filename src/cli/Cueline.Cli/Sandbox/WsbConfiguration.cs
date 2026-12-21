using System.Xml.Linq;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// A Windows Sandbox configuration: what a <c>.wsb</c> file says, and what <c>wsb start --config</c> is given.
/// <para>
/// Every element written is one Microsoft documents for the <c>.wsb</c> file
/// (learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file).
/// The ones that could carry the person's own work into the frame — the clipboard, the microphone, the
/// camera, the printers — are always written as <c>Disable</c>, never left to the default: the default
/// for the clipboard and the microphone is on.
/// </para>
/// </summary>
/// <param name="Folders">The folders shared with the Sandbox, mapped before the logon command runs.</param>
/// <param name="LogonCommand">What runs once the Sandbox has signed in, or <c>null</c> for nothing.</param>
/// <param name="Networking">Whether the Sandbox has a network.</param>
/// <param name="VGpu">Whether it shares the graphics card.</param>
/// <param name="MemoryInMB">How much memory it gets.</param>
internal sealed record WsbConfiguration(
    IReadOnlyList<MappedFolder> Folders,
    string? LogonCommand,
    bool Networking,
    bool VGpu,
    int MemoryInMB)
{
    /// <summary>
    /// The configuration as XML: indented for a <c>.wsb</c> file a person may open, on one line for
    /// <c>wsb start --config</c>, which takes it as one argument.
    /// </summary>
    public string ToXml(bool indented = true)
    {
        var root = new XElement(
            "Configuration",
            new XElement("vGPU", VGpu ? "Enable" : "Disable"),
            new XElement("Networking", Networking ? "Enable" : "Disable"),
            new XElement("MemoryInMB", MemoryInMB),
            new XElement("ClipboardRedirection", "Disable"),
            new XElement("AudioInput", "Disable"),
            new XElement("VideoInput", "Disable"),
            new XElement("PrinterRedirection", "Disable"),
            new XElement(
                "MappedFolders",
                Folders.Select(f => new XElement(
                    "MappedFolder",
                    new XElement("HostFolder", f.HostFolder),
                    new XElement("SandboxFolder", f.SandboxFolder),
                    new XElement("ReadOnly", f.ReadOnly ? "true" : "false")))));

        if (LogonCommand is not null)
            root.Add(new XElement("LogonCommand", new XElement("Command", LogonCommand)));

        return root.ToString(indented ? SaveOptions.None : SaveOptions.DisableFormatting);
    }
}
