namespace Cueline.Render;

/// <summary>What a pruning removed, and anything it declined to do and why.</summary>
internal sealed class PruneReport
{
    private readonly List<string> _warnings = [];

    /// <summary>How many files were removed, and how many bytes they took.</summary>
    public PruneResult Removed { get; private set; }

    /// <summary>Why something was left alone that a project might expect to have been pruned.</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    internal void Add(int files, long bytes) => Removed += new PruneResult(files, bytes);

    internal PruneReport Warn(string warning)
    {
        _warnings.Add(warning);

        return this;
    }
}
