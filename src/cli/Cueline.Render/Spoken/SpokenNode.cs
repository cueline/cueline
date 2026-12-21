namespace Cueline.Render.Spoken;

/// <summary>A piece of a paragraph, as one engine will say it.</summary>
internal abstract record SpokenNode
{
    /// <summary>This piece's part of the cache key.</summary>
    public abstract string Canonical { get; }

    /// <summary>This piece as plain text.</summary>
    public abstract string Plain { get; }
}
