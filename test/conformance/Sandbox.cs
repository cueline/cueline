namespace Cueline.Conformance;

/// <summary>Where the cases are kept, and where the stories they come from are.</summary>
internal static class Sandbox
{
    /// <summary>
    /// The folder of frozen cases in the source tree — not a copy in the build output. Freezing
    /// writes here, and a pattern written into <c>bin/</c> would be gone with the next clean.
    /// </summary>
    public static string Cases => Path.Combine(Root, "cases");

    /// <summary>The Atlas example: its <c>cueline.json</c>, and the renders that cases are frozen from.</summary>
    public static string Example => Path.GetFullPath(Path.Combine(Root, "..", "fixtures", "atlas"));

    /// <summary>This project's own folder, found by walking up from the build output.</summary>
    public static string Root
    {
        get
        {
            for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
            {
                if (File.Exists(Path.Combine(at.FullName, "Cueline.Conformance.csproj")))
                    return at.FullName;
            }

            throw new InvalidOperationException(
                $"No Cueline.Conformance.csproj above '{AppContext.BaseDirectory}'. The conformance " +
                "project is run from its own build output, which sits under it.");
        }
    }
}
