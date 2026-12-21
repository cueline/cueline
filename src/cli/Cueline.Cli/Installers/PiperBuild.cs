using Cueline.Render.Speech;

namespace Cueline.Cli.Installers;

/// <summary>One ready-built Piper program for one system, as its release publishes it.</summary>
/// <param name="Asset">The file's name in the release.</param>
/// <param name="Sha256">Its SHA-256, pinned here: the release publishes none.</param>
/// <param name="Size">Its size in bytes.</param>
internal sealed record PiperBuild(string Asset, string Sha256, long Size)
{
    /// <summary>Where it is downloaded from.</summary>
    public string Url => $"https://github.com/rhasspy/piper/releases/download/{PiperTool.Release}/{Asset}";
}
