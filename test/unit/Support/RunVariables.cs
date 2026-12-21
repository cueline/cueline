using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// The tests that set the variables <c>cueline render</c> hands a test run. Those variables are the
/// process's own, read by every run, so these tests run alone, after all the others.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RunVariablesCollection
{
    /// <summary>The collection's name.</summary>
    public const string Name = "Run variables";
}

/// <summary>
/// Sets the variables of one kind of run for as long as it lives, and puts back what was there.
/// </summary>
internal sealed class RunVariables : IDisposable
{
    private readonly Dictionary<string, string?> _before = new(StringComparer.Ordinal);

    private RunVariables(IReadOnlyDictionary<string, string?> set)
    {
        foreach (var name in ContractEnvironment.SetForTests)
            _before[name] = Environment.GetEnvironmentVariable(name);

        foreach (var name in ContractEnvironment.SetForTests)
            Environment.SetEnvironmentVariable(name, set.GetValueOrDefault(name));
    }

    /// <summary>A plain test run: none of the variables set.</summary>
    public static RunVariables Plain() => new(new Dictionary<string, string?>());

    /// <summary>A filmed run, in <paramref name="language"/> when one is given.</summary>
    public static RunVariables Record(string? language = null) => new(new Dictionary<string, string?>
    {
        [ContractEnvironment.Record] = "1",
        [ContractEnvironment.Language] = language,
    });

    /// <summary>A measuring run.</summary>
    public static RunVariables Measure() => new(new Dictionary<string, string?> { [ContractEnvironment.Measure] = "1" });

    /// <summary>A frames-only run.</summary>
    public static RunVariables Frames() => new(new Dictionary<string, string?> { [ContractEnvironment.Frames] = "1" });

    /// <summary>Only the language variable, set to <paramref name="value"/>.</summary>
    public static RunVariables Language(string value) => new(new Dictionary<string, string?> { [ContractEnvironment.Language] = value });

    public void Dispose()
    {
        foreach (var (name, value) in _before)
            Environment.SetEnvironmentVariable(name, value);
    }
}
