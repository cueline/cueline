namespace Cueline.Cli.Installers;

/// <summary>One file of a voice: where it lies in the voice repository, and what it must hash to.</summary>
/// <param name="Path">Its path in the repository, e.g. <c>pl/pl_PL/gosia/medium/pl_PL-gosia-medium.onnx</c>.</param>
/// <param name="Hash">The expected hash, lower-case hex.</param>
/// <param name="Algorithm"><c>sha256</c>, or <c>git-sha1</c> for a small file Hugging Face keeps in git rather than in LFS.</param>
/// <param name="SavedAs">The file name it is saved under in the voices folder.</param>
/// <param name="Size">Its size in bytes, or <c>null</c> where the repository's listing gives none.</param>
internal sealed record VoiceFile(string Path, string Hash, string Algorithm, string SavedAs, long? Size = null);
