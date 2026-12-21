namespace Cueline.Tests;

/// <summary>
/// A folder of a test's own under the system's temporary folder, deleted with the test. Read as its
/// path wherever a string is expected.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    /// <summary>The folder; created by whatever writes into it first.</summary>
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public static implicit operator string(TempFolder folder) => folder.Path;

    /// <summary>The folder, made now for a test that writes into it directly.</summary>
    public TempFolder Created()
    {
        Directory.CreateDirectory(Path);

        return this;
    }

    /// <summary>A folder of that name inside it, made now.</summary>
    public string Folder(string name)
    {
        var folder = System.IO.Path.Combine(Path, name);

        Directory.CreateDirectory(folder);

        return folder;
    }

    public override string ToString() => Path;

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }
}
