using System.Globalization;

using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>The name every per-step file shares — the still, the clip, the inset — so the renderer finds each by its step.</summary>
public sealed class StepFilesTests
{
    /// <summary>Why: files are found by name; two digits keep them in step order in any folder listing.</summary>
    [Theory]
    [InlineData(1, "step-01")]
    [InlineData(7, "step-07")]
    [InlineData(42, "step-42")]
    [InlineData(123, "step-123")]
    public void A_step_is_named_with_at_least_two_digits(int step, string expected)
        => Assert.Equal(expected, StepFiles.Stem(step));

    /// <summary>Why: the extension is added as given, dot and all, so every kind of file shares one stem.</summary>
    [Fact]
    public void The_extension_is_added_as_given()
    {
        Assert.Equal("step-07.png", StepFiles.Named(7, ".png"));
        Assert.Equal("step-07.mp4", StepFiles.Named(7, ".mp4"));
        Assert.Equal("step-07", StepFiles.Named(7, string.Empty));
    }

    /// <summary>Why: a machine whose culture writes other digits must still name the files the renderer looks for.</summary>
    [Fact]
    public void The_name_is_the_same_whatever_the_culture()
    {
        var was = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA") { NumberFormat = { NativeDigits = ["٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩"] } };

            Assert.Equal("step-07", StepFiles.Stem(7));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }
}
