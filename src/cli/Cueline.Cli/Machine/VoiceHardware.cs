namespace Cueline.Cli;

/// <summary>What Cueline Voice's requirements are checked against.</summary>
/// <param name="MemoryBytes">The physical memory.</param>
/// <param name="FreeDiskBytes">The free space where the program keeps its data.</param>
/// <param name="NvidiaSmi">What <c>nvidia-smi</c> printed, or <c>null</c> where it is not there.</param>
internal sealed record VoiceHardware(long MemoryBytes, long FreeDiskBytes, string? NvidiaSmi);
