// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.

namespace Cueline.Artifacts;

/// <summary>The codes of what <see cref="StoryChecks"/> finds — the same at build time and on the command line.</summary>
internal static class StoryCodes
{
    /// <summary>A story does not say a name <c>"meta"</c> requires.</summary>
    public const string MissingMeta = "CUE001";

    /// <summary>A story says a name <c>"meta"</c> does not declare.</summary>
    public const string UnknownMeta = "CUE002";

    /// <summary>A story says a value the name's <c>"values"</c> do not allow.</summary>
    public const string MetaValue = "CUE003";

    /// <summary>A story says a value that is not of the name's <c>"type"</c>.</summary>
    public const string MetaType = "CUE004";

    /// <summary>A declaration in <c>"meta"</c> contradicts itself: an unknown type, a default or a value not of its type.</summary>
    public const string MetaDeclaration = "CUE005";

    /// <summary>A <c>[CuelineSetting]</c> names no setting, or one a story may not set.</summary>
    public const string UnknownSetting = "CUE010";

    /// <summary>A <c>[CuelineSetting]</c> value the setting cannot take.</summary>
    public const string SettingValue = "CUE011";

    /// <summary>A story names a line <c>"lines"</c> does not have.</summary>
    public const string UnknownLine = "CUE020";

    /// <summary>Two stories of one line have the same <c>Order</c>.</summary>
    public const string SameOrder = "CUE021";
}
