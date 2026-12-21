using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>Whether two folders of <c>cueline.json</c> are one place, however each is written — the check behind the folder rules.</summary>
public sealed class ProjectPathsSamePlaceTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cueline-same-place");

    /// <summary>Why: a trailing separator, a dot or a step up and back must not make one folder look like two.</summary>
    [Fact]
    public void One_folder_written_differently_is_the_same_place()
    {
        var films = Path.Combine(Root, "films");

        Assert.True(ProjectPaths.SamePlace(films, films + Path.DirectorySeparatorChar));
        Assert.True(ProjectPaths.SamePlace(films, Path.Combine(Root, ".", "films")));
        Assert.True(ProjectPaths.SamePlace(films, Path.Combine(Root, "other", "..", "films")));
    }

    /// <summary>Why: a folder inside another is not the same place; that is the other rule's job.</summary>
    [Fact]
    public void Different_folders_are_not_the_same_place()
    {
        Assert.False(ProjectPaths.SamePlace(Path.Combine(Root, "films"), Path.Combine(Root, "film")));
        Assert.False(ProjectPaths.SamePlace(Root, Path.Combine(Root, "films")));
    }

    /// <summary>Why: Windows does not tell "Films" from "films"; elsewhere they are two folders.</summary>
    [Fact]
    public void Case_counts_only_where_the_file_system_counts_it()
    {
        var same = ProjectPaths.SamePlace(Path.Combine(Root, "Films"), Path.Combine(Root, "films"));

        Assert.Equal(OperatingSystem.IsWindows(), same);
        Assert.Equal(
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal,
            ProjectPaths.PathComparison);
    }
}
