namespace Cueline;

/// <summary>
/// Changes one setting of <c>cueline.json</c> for this story's films only: a dotted key, then its
/// value as text — read the way the key is, so <c>"0.5"</c> is a number for a number, <c>"true"</c> a
/// switch for a switch, and an object or a list is written as JSON.
/// <para>
/// Laid over the file after the story's line and before a variant, so a variant still has the last
/// word on how it is cut. Only what may differ from film to film can be set here: where the cache is,
/// the lines and variants themselves, the index, the brand and the other settings of the project as a
/// whole are refused when the story is read.
/// </para>
/// <example>
/// <code>
/// [CuelineSetting("look.watermark.opacity", "0.4")]
/// [CuelineSetting("look.highlight", "outline")]
/// [CuelineSetting("look.outro", null)]
/// public sealed class HowToExport : PlaywrightStoryTest { }
/// </code>
/// </example>
/// </summary>
/// <param name="key">The setting, as a dotted path: <c>look.watermark.opacity</c>, <c>voices.pl.rate</c>.</param>
/// <param name="value">Its value as text, or <c>null</c> to switch it off, as <c>null</c> does in the file.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CuelineSettingAttribute(string key, string? value) : Attribute
{
    /// <summary>The setting, as a dotted path.</summary>
    public string Key { get; } = string.IsNullOrWhiteSpace(key)
        ? throw new ArgumentException("A setting's key cannot be empty.", nameof(key))
        : key.Trim();

    /// <summary>Its value as text, or <c>null</c> to switch it off.</summary>
    public string? Value { get; } = value;
}
