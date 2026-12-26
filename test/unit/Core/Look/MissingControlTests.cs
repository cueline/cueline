using Cueline.Artifacts;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>A desktop control that was to be covered and never found.</summary>
public sealed class MissingControlTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public MissingControlTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    /// <summary>
    /// Why: an uncovered control is a leak; the report has to name it even when others were covered.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Is_written_as_missing_and_warned_about_by_name()
    {
        using var said = new StringWriter();

        var file = RedactionsFile.Write(1, root, missing: [new UnreadSelector("with automation id 'iban'", "step 3")]);
        Cut.ReportRedactions(root, "en", said);

        Assert.Contains("\"missing\"", File.ReadAllText(file));
        Assert.Contains(
            "WARNING: redaction en: the control with automation id 'iban' (step 3) was never found, so it was NOT covered",
            said.ToString());
    }
}
