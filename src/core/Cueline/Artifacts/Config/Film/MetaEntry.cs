using System.Text.Json;

namespace Cueline.Artifacts;

/// <summary>
/// One name a story may say about itself with <c>[CuelineMeta]</c>:
/// <c>"meta": { "category": { "required": true, "values": ["customers", "projects"] } }</c>.
/// </summary>
internal sealed record MetaEntry
{
    /// <summary>The types a value may be declared as.</summary>
    public static readonly IReadOnlyList<string> Types = ["string", "int", "bool"];

    /// <summary>Whether every story has to say it.</summary>
    public bool Required { get; init; }

    /// <summary>What a story that does not say it is taken to say, or <c>null</c> for nothing.</summary>
    public JsonElement? Default { get; init; }

    /// <summary><c>"string"</c> (the default), <c>"int"</c> or <c>"bool"</c>.</summary>
    public string Type { get; init; } = "string";

    /// <summary>The values it may take; any value of its type when empty.</summary>
    public JsonElement[] Values { get; init; } = [];
}
