namespace Cueline.Artifacts;

/// <summary>One row of <see cref="ConfigKeys.Rules"/>: a key and everything below it, unless a longer row says otherwise.</summary>
/// <param name="Prefix">The key, as a dotted path.</param>
/// <param name="Reach">How far it reaches.</param>
/// <param name="Stage">When it is read.</param>
internal sealed record ConfigKeyRule(string Prefix, SettingReach Reach, SettingStage Stage);
