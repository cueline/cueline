namespace Cueline;

/// <summary>What a <see cref="Redaction"/> covers.</summary>
public enum RedactionKind
{
    /// <summary>An element an engine finds: a locator, an automation element.</summary>
    Element,

    /// <summary>Every element matching a CSS selector.</summary>
    Selector,

    /// <summary>Every piece of text matching a pattern.</summary>
    Text,

    /// <summary>A fixed rectangle.</summary>
    Area,

    /// <summary>A desktop control, by AutomationId.</summary>
    AutomationId,
}
