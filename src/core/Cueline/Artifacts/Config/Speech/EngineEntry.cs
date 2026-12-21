namespace Cueline.Artifacts;

/// <summary>How to run one speech engine. <c>{voice}</c> and <c>{out}</c> are replaced.</summary>
internal sealed record EngineEntry(string Command, string[] Args, string Extension);
