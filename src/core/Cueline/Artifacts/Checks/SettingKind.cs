// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.
namespace Cueline.Artifacts;

/// <summary>How the text of a <c>[CuelineSetting]</c> is read for a key.</summary>
internal enum SettingKind
{
    /// <summary>Text, taken as written.</summary>
    Text,

    /// <summary>A number, written with a dot.</summary>
    Number,

    /// <summary><c>true</c> or <c>false</c>.</summary>
    Switch,

    /// <summary>An object or a list, written as JSON.</summary>
    Json,
}
