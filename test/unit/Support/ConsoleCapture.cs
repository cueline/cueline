namespace Cueline.Tests;

/// <summary>
/// The tests that read what a command prints, or run it in a folder of their own. The console and the
/// current folder are the process's own, so these tests run alone, after all the others.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleCollection
{
    /// <summary>The collection's name.</summary>
    public const string Name = "Console";
}

/// <summary>
/// What is written to the console while it lives, and optionally a current folder of its own; both
/// are put back when it is disposed.
/// </summary>
internal sealed class ConsoleCapture : IDisposable
{
    private readonly TextWriter _out = Console.Out;
    private readonly TextWriter _error = Console.Error;
    private readonly string _folder = Directory.GetCurrentDirectory();
    private readonly StringWriter _written = new();
    private readonly StringWriter _complained = new();

    /// <summary>Starts capturing, in <paramref name="folder"/> when one is given.</summary>
    public ConsoleCapture(string? folder = null)
    {
        Console.SetOut(_written);
        Console.SetError(_complained);

        if (folder is not null)
            Directory.SetCurrentDirectory(folder);
    }

    /// <summary>What was written to standard output.</summary>
    public string Out => _written.ToString();

    /// <summary>What was written to standard error.</summary>
    public string Error => _complained.ToString();

    public void Dispose()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
        Directory.SetCurrentDirectory(_folder);
        _written.Dispose();
        _complained.Dispose();
    }
}
