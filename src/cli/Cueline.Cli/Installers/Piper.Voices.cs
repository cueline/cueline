using System.Text.Json;

using Cueline.Render.Speech;

namespace Cueline.Cli.Installers;

internal static partial class Piper
{
    /// <summary>
    /// The voices to install when none is named: each language's Piper voice from <c>cueline.json</c>
    /// that is written as a name, and Cueline's suggestion for a language with no voice yet. A project
    /// that reads every language with another engine gets the suggestions for its languages — it is
    /// installing Piper to try it — and with nothing to go by, the English voice.
    /// </summary>
    public static IReadOnlyList<string> VoicesFor(Render.RenderConfig? project)
    {
        if (project is null)
            return [DefaultVoice];

        var voices = new List<string>();

        foreach (var language in project.Languages)
        {
            if (!project.Voices.TryGetValue(language, out var voice))
                voices.Add(VoiceChoices.Suggest("piper", language));
            else if (voice.Engine == "piper" && PiperTool.IsName(voice.Voice))
                voices.Add(voice.Voice);
        }

        // A project whose Piper voices are files of its own needs none downloaded.
        if (project.Voices.Values.Any(v => v.Engine == "piper"))
            return [.. voices.Where(v => v.Length > 0).Distinct(StringComparer.Ordinal)];

        var named = voices.Concat(project.Languages.Select(l => VoiceChoices.Suggest("piper", l)))
            .Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();

        return named.Count == 0 ? [DefaultVoice] : named;
    }

    /// <summary>One voice: found, or downloaded and checked, with its licence said and kept.</summary>
    private static async Task VoiceAsync(
        string home, string voice, TextWriter output, bool dryRun, HttpClient http, CancellationToken cancellationToken)
    {
        if (!PiperTool.IsName(voice))
            throw new CuelineException(
                $"'{voice}' is a file, not a voice's name. Name a voice as Piper's index does, e.g. {DefaultVoice}; " +
                "cueline install piper --list shows them.");

        var folder = PiperTool.VoicesFolder(home);
        var card = Path.Combine(folder, $"{voice}.MODEL_CARD.md");

        if (PiperTool.Model(home, voice) is { } model)
        {
            output.WriteLine($"voice {voice} is already installed: {model}{LicenceNote(card)}");

            return;
        }

        var (revision, files) = await FilesAsync(http, voice, cancellationToken);
        var pinned = Pinned.Any(p => p.Name == voice);

        output.WriteLine($"Downloading the voice {voice} from {VoicesRepository} (revision {revision[..10]}{(pinned ? ", pinned in Cueline" : string.Empty)}):");

        foreach (var file in files)
            output.WriteLine($"  {file.Path}  {(file.Algorithm == "sha256" ? "SHA-256" : "git SHA-1")} {file.Hash}");

        output.WriteLine($"It lands in {folder}");

        // The hashes of a voice Cueline does not pin come from the same Hugging Face API as the
        // files, so they prove the download is whole, not that the repository is what it was.
        if (!pinned)
            output.WriteLine(
                "Note: this voice is not pinned in Cueline. Its hashes come from Hugging Face at the current revision, " +
                "so they catch a broken download but trust the repository as it is today.");

        if (dryRun)
            return;

        Directory.CreateDirectory(folder);

        var parts = files.Select(f => (File: f, Part: Path.Combine(folder, f.SavedAs + ".part"))).ToList();

        try
        {
            foreach (var (file, part) in parts)
                await DownloadAsync(http, $"{VoicesRepository}/resolve/{revision}/{file.Path}", part, file.Hash, file.Algorithm, null, cancellationToken);

            // Only when every file has arrived and matched. The model goes last: Piper's engine takes
            // a voice as installed when its .onnx and .onnx.json are both there.
            foreach (var (file, part) in parts.OrderBy(p => p.File.SavedAs.EndsWith(".onnx", StringComparison.Ordinal)))
                File.Move(part, Path.Combine(folder, file.SavedAs), overwrite: true);
        }
        finally
        {
            foreach (var (_, part) in parts)
            {
                if (File.Exists(part))
                    File.Delete(part);
            }
        }

        output.WriteLine($"Installed and checked: {Path.Combine(folder, voice + ".onnx")}{LicenceNote(card)}");
    }

    /// <summary>What a voice's model card says about its licence, as lines to print — or nothing when there is no card.</summary>
    private static string LicenceNote(string card)
    {
        if (!File.Exists(card))
            return string.Empty;

        var text = File.ReadAllText(card);
        var licence = $"\n  licence: {Licence(text) ?? "not stated in its model card"} (the model card is kept as {card})";

        return OriginWarning(text) is { } warning ? $"{licence}\n  {warning}" : licence;
    }

    /// <summary>
    /// The warning for a voice whose model card names the Lessac voice or dataset, or <c>null</c> for any other.
    /// The licence a card names is that of the voice's own dataset (CC0, say); it does not cover the voice it was
    /// fine-tuned from, and the Lessac dataset is licensed for research only.
    /// </summary>
    public static string? OriginWarning(string card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return card.Contains("lessac", StringComparison.OrdinalIgnoreCase)
            ? "warning: the model card names Lessac as an origin of this voice, and the Lessac dataset is licensed for research only:\n" +
              $"    {LessacLicence}\n" +
              "    Whether that binds this voice is not settled. For films you publish commercially,\n" +
              $"    {DefaultVoice} and the cloud engines carry no such question."
            : null;
    }

    /// <summary>
    /// The licence a model card names. Cards come in two shapes: a line <c>* License: CC0</c> under
    /// the dataset, or a <c>## License</c> heading with the licence on the line after.
    /// </summary>
    public static string? Licence(string card)
    {
        ArgumentNullException.ThrowIfNull(card);

        var lines = card.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()).ToList();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimStart('*', '-', ' ');

            if (line.StartsWith("License:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Licence:", StringComparison.OrdinalIgnoreCase))
                return line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim() is { Length: > 0 } named ? named : null;

            if (line.TrimStart('#', ' ').Equals("License", StringComparison.OrdinalIgnoreCase))
                return lines.Skip(i + 1).FirstOrDefault(l => l.Length > 0);
        }

        return null;
    }

    /// <summary>
    /// The files of a voice and what each must hash to: pinned, for the voices Cueline suggests; from
    /// Hugging Face's API otherwise — at one revision, read once, so the hashes and the files agree.
    /// </summary>
    internal static async Task<(string Revision, IReadOnlyList<VoiceFile> Files)> FilesAsync(
        HttpClient http, string voice, CancellationToken cancellationToken)
    {
        if (Pinned.FirstOrDefault(p => p.Name == voice) is { } pinned)
            return (PinnedRevision, pinned.Files);

        using var repository = await JsonAsync(http, VoicesApi, cancellationToken);
        var revision = repository.RootElement.TryGetProperty("sha", out var sha) && sha.GetString() is { Length: 40 } s && s.All(char.IsAsciiHexDigit)
            ? s
            : throw new CuelineException($"{VoicesApi} did not say which revision the voices are at; nothing was downloaded.");

        using var index = await JsonAsync(http, $"{VoicesRepository}/resolve/{revision}/voices.json", cancellationToken);

        if (!index.RootElement.TryGetProperty(voice, out var entry) || !entry.TryGetProperty("files", out var listed))
            throw new CuelineException(
                $"Piper has no voice called '{voice}'. See them with: cueline install piper --list [language]");

        var model = listed.EnumerateObject().Select(f => f.Name).FirstOrDefault(n => n.EndsWith($"/{voice}.onnx", StringComparison.Ordinal))
            ?? throw new CuelineException($"Piper's index names no model file for '{voice}'.");
        var folder = model[..model.LastIndexOf('/')];

        if (folder.Split('/').Any(part => part is "" or "." or ".."))
            throw new CuelineException($"Piper's index names an odd folder for '{voice}' ({folder}); nothing was downloaded.");

        using var tree = await JsonAsync(http, $"{VoicesApi}/tree/{revision}/{folder}", cancellationToken);

        var files = new List<VoiceFile>();

        foreach (var (name, savedAs) in new[] { ($"{voice}.onnx", $"{voice}.onnx"), ($"{voice}.onnx.json", $"{voice}.onnx.json"), ("MODEL_CARD", $"{voice}.MODEL_CARD.md") })
        {
            if (Listed(tree.RootElement, $"{folder}/{name}", savedAs, optional: name == "MODEL_CARD") is { } file)
                files.Add(file);
        }

        return (revision, files);
    }

    /// <summary>
    /// One file of a voice as Hugging Face's tree lists it, with the hash to check it by; <c>null</c>
    /// for an optional file that is not there.
    /// </summary>
    private static VoiceFile? Listed(JsonElement tree, string path, string savedAs, bool optional)
    {
        var item = tree.EnumerateArray().FirstOrDefault(e => e.TryGetProperty("path", out var p) && p.GetString() == path);

        if (item.ValueKind != JsonValueKind.Object)
            return optional ? null : throw new CuelineException($"Hugging Face lists no {path}; nothing was downloaded.");

        // A large file is kept in LFS, and its LFS id is the SHA-256 of the file itself. A small one
        // is kept in git, and its id is git's SHA-1 of the file — which can be checked just the same.
        return item.TryGetProperty("lfs", out var lfs) && lfs.ValueKind == JsonValueKind.Object && lfs.TryGetProperty("oid", out var oid)
            ? new VoiceFile(path, Hex(oid.GetString(), 64, path), "sha256", savedAs)
            : new VoiceFile(path, Hex(item.GetProperty("oid").GetString(), 40, path), "git-sha1", savedAs);
    }

    private static string Hex(string? value, int length, string path)
        => value is { } v && v.Length == length && v.All(char.IsAsciiHexDigit)
            ? v.ToLowerInvariant()
            : throw new CuelineException($"Hugging Face gave no usable hash for {path}; nothing was downloaded.");

    /// <summary>
    /// Lists the voices Piper has for <paramref name="language"/> — or for every language the project
    /// ships — with the ones already installed marked.
    /// </summary>
    public static async Task<int> ListAsync(
        IMachine machine, IReadOnlyList<string?> languages, TextWriter output, HttpClient? http = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(output);

        var home = Home(machine);
        var catalog = new PiperVoices(http);

        foreach (var language in languages)
        {
            var voices = await catalog.ListVoicesAsync(language, cancellationToken);

            output.WriteLine($"piper      {language ?? "all languages"} — {voices.Count} voice(s); + installed, * suggested");

            foreach (var voice in voices)
            {
                var mark = PiperTool.Model(home, voice.Id) is not null ? "+"
                    : Pinned.Any(p => p.Name == voice.Id) ? "*"
                    : " ";

                output.WriteLine($"  {mark} {voice.Id,-36} {voice.Language,-12} {voice.Description}");
            }
        }

        output.WriteLine();
        output.WriteLine("Install one: cueline install piper --voice <voice>");

        return 0;
    }
}
