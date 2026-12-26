namespace Cueline.Cli.Installers;

/// <summary>
/// A default voice, pinned: the revision of the voice repository it is downloaded from, and the
/// SHA-256 of each of its files at that revision. Pinned voices are checked against these, not
/// against anything the server says at the time of the download. So are the sizes, and the licence
/// its model card names, said before anything is downloaded.
/// </summary>
internal sealed record PinnedVoice(string Name, string Folder, string Model, string Config, string Card)
{
    public required string Licence { get; init; }

    public required long ModelSize { get; init; }

    public required long ConfigSize { get; init; }

    public required long CardSize { get; init; }

    public long Size => ModelSize + ConfigSize + CardSize;

    /// <summary>The files, with what each must hash to.</summary>
    public IReadOnlyList<VoiceFile> Files =>
    [
        new($"{Folder}/{Name}.onnx", Model, "sha256", $"{Name}.onnx", ModelSize),
        new($"{Folder}/{Name}.onnx.json", Config, "sha256", $"{Name}.onnx.json", ConfigSize),
        new($"{Folder}/MODEL_CARD", Card, "sha256", $"{Name}.MODEL_CARD.md", CardSize),
    ];
}
