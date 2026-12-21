using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>What reads the text in a film's frames for cueline scan: Windows' own OCR, and nothing elsewhere.</summary>
public sealed class TextReadersTests
{
    /// <summary>
    /// Why: on Windows the OCR assembly is loaded from the tool's ocr folder at run time, never referenced;
    /// it either reads text or says why not, and lists the languages Windows can read.
    /// </summary>
    [Fact]
    public void On_windows_the_ocr_loads_or_says_why_not()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows' OCR exists only on Windows.");

        var reader = TextReaders.ForThisMachine("en-US", out var why);

        Assert.True(reader is not null || why is not null);
        Assert.True(reader is null || reader.Name.StartsWith("Windows OCR", StringComparison.Ordinal));
        Assert.NotNull(TextReaders.Languages());
    }

    /// <summary>Why: another system has no OCR to load, which is said and is not a failure.</summary>
    [Fact]
    public void Elsewhere_nothing_reads_and_that_is_said()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has its OCR.");

        Assert.Null(TextReaders.ForThisMachine("en-US", out var why));
        Assert.Equal(TextReaders.UnavailableOnThisOs, why);
        Assert.Null(TextReaders.Languages());
    }
}
