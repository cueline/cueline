using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>Which fonts this machine has, read the way the platform keeps them.</summary>
public sealed class InstalledFontsTests
{
    [Theory]
    [InlineData("Inter.ttf", "Inter (TrueType)")]
    [InlineData("Inter-Bold.OTF", "Inter-Bold (OpenType)")]
    [InlineData("Fira.otc", "Fira (OpenType)")]
    [InlineData("Noto.ttc", "Noto (TrueType)")]
    public void Names_a_font_file_as_the_registry_would(string file, string name)
        => Assert.Equal(name, InstalledFonts.RegistryName(file));

    [Fact]
    public void Compares_names_by_their_letters_and_digits_in_any_case()
        => Assert.Equal("intervariable2truetype", InstalledFonts.Key("Inter Variable-2 (TrueType)"));

    [Fact]
    public void An_entry_without_a_kind_in_brackets_is_its_faces()
        => Assert.Equal(["Cambria", "Cambria Math"], InstalledFonts.FromRegistryName("Cambria & Cambria Math"));

    /// <summary>
    /// Why: the check runs before every render on every system. Whatever the system, it answers — a
    /// list, empty on a machine with no fonts — rather than failing the render.
    /// </summary>
    [Fact]
    public void Answers_on_any_system()
    {
        var fonts = InstalledFonts.OfThisMachine();

        Assert.NotNull(fonts);

        if (OperatingSystem.IsWindows())
            Assert.Contains(fonts, f => InstalledFonts.Key(f).StartsWith("arial", StringComparison.Ordinal));
    }

    [Fact]
    public void Finds_the_files_of_a_font_on_windows_only()
    {
        var files = InstalledFonts.FilesOfThisMachine(["Arial"]);

        if (!OperatingSystem.IsWindows())
        {
            Assert.Null(files);

            return;
        }

        Assert.NotNull(files);
        Assert.Contains(files, f => f.Family == "Arial" && File.Exists(f.Path));
    }
}
