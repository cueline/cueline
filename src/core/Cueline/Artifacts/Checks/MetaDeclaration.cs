// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.
namespace Cueline.Artifacts;

/// <summary>
/// One name a story may say about itself with <c>[CuelineMeta]</c>, as <c>"meta"</c> in
/// <c>cueline.json</c> declares it for the story's line: whether it has to, of what type, with what
/// default and which values. Values are kept as text — a number as written, a switch as
/// <c>true</c>/<c>false</c> — because that is what the attribute holds.
/// </summary>
internal sealed class MetaDeclaration
{
    /// <summary>The types a value may be declared as.</summary>
    public static readonly IReadOnlyList<string> Types = ["string", "int", "bool"];

    /// <summary>A declaration.</summary>
    /// <param name="name">The name.</param>
    /// <param name="required">Whether every story has to say it.</param>
    /// <param name="type"><c>"string"</c>, <c>"int"</c> or <c>"bool"</c>.</param>
    /// <param name="default">What a story that does not say it is taken to say, or <c>null</c>.</param>
    /// <param name="values">The values it may take; any value of its type when empty.</param>
    public MetaDeclaration(string name, bool required = false, string type = "string", string? @default = null, IReadOnlyList<string>? values = null)
    {
        Name = name;
        Required = required;
        Type = string.IsNullOrEmpty(type) ? "string" : type;
        Default = @default;
        Values = values ?? [];
    }

    /// <summary>The name.</summary>
    public string Name { get; }

    /// <summary>Whether every story has to say it. A default says it for a story that does not.</summary>
    public bool Required { get; }

    /// <summary><c>"string"</c>, <c>"int"</c> or <c>"bool"</c>.</summary>
    public string Type { get; }

    /// <summary>What a story that does not say it is taken to say, or <c>null</c> for nothing.</summary>
    public string? Default { get; }

    /// <summary>The values it may take; any value of its type when empty.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>
    /// This declaration with some fields changed — what a line's <c>"meta"</c> does to the file's,
    /// field by field. A field left <c>null</c> (or <paramref name="setDefault"/> false) is kept.
    /// </summary>
    public MetaDeclaration With(bool? required = null, string? type = null, bool setDefault = false, string? @default = null, IReadOnlyList<string>? values = null)
        => new(Name, required ?? Required, type ?? Type, setDefault ? @default : Default, values ?? Values);
}
