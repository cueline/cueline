namespace Cueline.Tests;

/// <summary>The repository the tests are built from, for tests that read its source files.</summary>
internal static class SourceTree
{
    /// <summary>The folder holding <c>Cueline.slnx</c>, found by walking up from the test output.</summary>
    public static string Root { get; } = Find();

    private static string Find()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, "Cueline.slnx")))
                return at.FullName;
        }

        throw new InvalidOperationException("The repository's root (Cueline.slnx) was not found above the tests.");
    }
}
