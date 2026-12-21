namespace Cueline.Artifacts;

/// <summary>When a setting is read: while the story is recorded, or when the recording is cut.</summary>
internal enum SettingStage
{
    /// <summary>Read while the story is said or recorded: changing it means recording again.</summary>
    Record,

    /// <summary>Read when the recording is cut into a film: a variant may change it.</summary>
    Cut,

    /// <summary>Read by neither: it is about the project rather than one film.</summary>
    None,
}
