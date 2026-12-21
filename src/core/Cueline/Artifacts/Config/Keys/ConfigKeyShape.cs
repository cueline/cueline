namespace Cueline.Artifacts;

/// <summary>What a key holds, as far as laying one file over another is concerned.</summary>
internal enum ConfigKeyShape
{
    /// <summary>A value: text, a number, a switch, a list. Replaced whole.</summary>
    Value,

    /// <summary>An object with keys of its own, each a setting. Merged key by key.</summary>
    Section,

    /// <summary>An object whose keys are the project's own: languages, engines, words. Merged key by key.</summary>
    Map,

    /// <summary>JSON kept as written and read by nobody but its own section: <c>project</c>, a line, a variant.</summary>
    Raw,
}
