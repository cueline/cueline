namespace Cueline.Artifacts;

/// <summary>
/// One key of <c>cueline.json</c>, as a dotted path — a map's own keys written <c>*</c>
/// (<c>voices.*.engine</c>) — with the type it is read as and how far it reaches.
/// </summary>
/// <param name="Path">The dotted path, in the case the file is written in.</param>
/// <param name="Type">The .NET type it is read as.</param>
/// <param name="Shape">Whether it is a value, a section, a map or raw JSON.</param>
/// <param name="Reach">How far it reaches. See <see cref="SettingReach"/>.</param>
/// <param name="Stage">When it is read. See <see cref="SettingStage"/>.</param>
internal sealed record ConfigKey(string Path, Type Type, ConfigKeyShape Shape, SettingReach Reach, SettingStage Stage)
{
    /// <summary>Whether a story's <c>[CuelineSetting]</c> may set it.</summary>
    public bool PerStory => Reach == SettingReach.Film;

    /// <summary>Whether a line may change it.</summary>
    public bool PerLine => Reach != SettingReach.Project;

    /// <summary>Whether a variant may change it: read by the cut and nothing else.</summary>
    public bool PerVariant => Reach == SettingReach.Film && Stage == SettingStage.Cut;

    /// <summary>How a value written as text — in a <c>[CuelineSetting]</c> — is read for it.</summary>
    public SettingKind Kind =>
        Type == typeof(string) ? SettingKind.Text
        : Type == typeof(bool) ? SettingKind.Switch
        : Type == typeof(int) || Type == typeof(long) || Type == typeof(double) || Type == typeof(float) || Type == typeof(decimal) ? SettingKind.Number
        : SettingKind.Json;
}
