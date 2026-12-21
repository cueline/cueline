using System.Globalization;

namespace Cueline.Artifacts;

/// <summary>The name every per-step file shares, whatever it holds: <c>step-07.png</c>, <c>step-07.mp4</c>.</summary>
internal static class StepFiles
{
    /// <summary>The name of one step's file without its extension: <c>step-07</c>.</summary>
    public static string Stem(int step) => string.Create(CultureInfo.InvariantCulture, $"step-{step:00}");

    /// <summary>The name of one step's file with <paramref name="extension"/> (with its dot): <c>step-07.mp4</c>.</summary>
    public static string Named(int step, string extension) => Stem(step) + extension;
}
