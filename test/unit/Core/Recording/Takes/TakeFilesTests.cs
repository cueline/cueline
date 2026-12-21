namespace Cueline.Tests;

/// <summary>The names of the lossless takes every engine records to, and clearing the ones an earlier run left.</summary>
public sealed class TakeFilesTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public TakeFilesTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => _folder.Dispose();

    /// <summary>Why: a browser run's folder may hold takes from runs before it; a new take must never overwrite one.</summary>
    [Fact]
    public void A_browser_take_gets_a_name_no_other_take_has()
    {
        var first = TakeFiles.Unique(0);
        var again = TakeFiles.Unique(0);

        Assert.NotEqual(first, again);
        Assert.StartsWith("take-0-", first, StringComparison.Ordinal);
        Assert.EndsWith(".mkv", first, StringComparison.Ordinal);
    }

    /// <summary>Why: a desktop run numbers its takes from 1 with two digits, overwriting the last run's of the same number.</summary>
    [Theory]
    [InlineData(1, "take-01.mkv")]
    [InlineData(12, "take-12.mkv")]
    public void A_desktop_take_is_numbered(int take, string expected)
        => Assert.Equal(expected, TakeFiles.Numbered(take));

    /// <summary>Why: clearing removes every take, whichever engine named it, and what else the caller names — nothing more.</summary>
    [Fact]
    public void Clearing_removes_the_takes_and_what_else_is_named_only()
    {
        foreach (var name in new[] { TakeFiles.Unique(0), TakeFiles.Numbered(1), "frame-1.png", "steps.json" })
            File.WriteAllText(Path.Combine(_folder, name), "x");

        TakeFiles.Clear(_folder, "frame-*.png");

        Assert.Equal(["steps.json"], Directory.EnumerateFiles(_folder).Select(Path.GetFileName));
    }

    /// <summary>Why: a first run has no folder yet; there is nothing to clear and nothing to fail on.</summary>
    [Fact]
    public void A_folder_that_is_not_there_holds_nothing_to_clear()
        => Assert.Null(Record.Exception(() => TakeFiles.Clear(Path.Combine(_folder, "not-there"))));
}
