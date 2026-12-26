using System.Runtime.InteropServices;

using Cueline.Render.Speech;

namespace Cueline.Cli.Installers;

/// <summary>
/// Piper: the free speech engine that runs on this machine, with no account, no card and no network
/// once its voice is downloaded — and with <c>cueline install piper</c>, no Python either.
/// <para>
/// <b>The program</b> is the ready-built one from the last release of
/// <a href="https://github.com/rhasspy/piper">rhasspy/piper</a> (MIT; the repository is archived,
/// and the project went on as OHF-Voice/piper1-gpl, a Python package under the GPL). That release is
/// the last with programs for Windows and Linux that need nothing else installed, and it reads the
/// voices published today. Its macOS archives lack the libraries the program needs, so on macOS the
/// program is left to <c>pipx install piper-tts</c>; the voices are still downloaded here.
/// </para>
/// <para>
/// <b>The voices</b> come from <a href="https://huggingface.co/rhasspy/piper-voices">rhasspy/piper-voices</a>
/// on Hugging Face. Each has a model card naming its own licence; it is shown when the voice is
/// installed and kept beside the model.
/// </para>
/// <para>
/// <b>Every file is checked before it is used</b>: the programs against the SHA-256 pinned below,
/// the default voices against SHA-256 pinned at one revision of the voice repository, and any other
/// voice against the hashes Hugging Face's own API gives for it at that revision. Over HTTPS only. A file that does not
/// match is deleted, and nothing is installed.
/// </para>
/// </summary>
internal static partial class Piper
{
    /// <summary>What Piper is for, in one sentence.</summary>
    public const string Purpose =
        "Piper reads the narration on this machine: free, offline once a voice is downloaded, and with no account.";

    /// <summary>The licence of the dataset behind <c>en_US-lessac</c>, the voice many others were fine-tuned from.</summary>
    private const string LessacLicence = "https://www.cstr.ed.ac.uk/projects/blizzard/2013/lessac_blizzard2013/license.html";

    /// <summary>The licences of what is downloaded, for the install to say before it downloads.</summary>
    public const string Licences =
        "Piper is MIT-licensed (github.com/rhasspy/piper). Its ready-built program carries espeak-ng " +
        "(GPL-3.0-or-later), which turns text into phonemes, and ONNX Runtime (MIT). Each voice has a " +
        "licence of its own, shown below and kept beside it.";

    /// <summary>The voice repository on Hugging Face.</summary>
    public const string VoicesRepository = PiperVoices.Repository;

    /// <summary>The API that describes the voice repository: each file's size and hash at a revision.</summary>
    public const string VoicesApi = "https://huggingface.co/api/models/rhasspy/piper-voices";

    /// <summary>The revision of the voice repository the pinned voices were checked at.</summary>
    public const string PinnedRevision = PiperVoices.Revision;

    /// <summary>The voice installed when nothing says which: the English one Cueline's own defaults name.</summary>
    public const string DefaultVoice = "en_US-ljspeech-high";

    /// <summary>
    /// The programs, by system and processor. SHA-256 computed from the release's files and checked
    /// against other projects that pin the same release; the release itself publishes no checksums.
    /// </summary>
    public static IReadOnlyDictionary<(HostOs Os, Architecture Architecture), PiperBuild> Builds { get; } =
        new Dictionary<(HostOs, Architecture), PiperBuild>
        {
            [(HostOs.Windows, Architecture.X64)] = new(
                "piper_windows_amd64.zip", "f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea", 22477236),
            [(HostOs.Linux, Architecture.X64)] = new(
                "piper_linux_x86_64.tar.gz", "a50cb45f355b7af1f6d758c1b360717877ba0a398cc8cbe6d2a7a3a26e225992", 26460462),
            [(HostOs.Linux, Architecture.Arm64)] = new(
                "piper_linux_aarch64.tar.gz", "fea0fd2d87c54dbc7078d0f878289f404bd4d6eea6e7444a77835d1537ab88eb", 26004717),
        };

    /// <summary>
    /// The voices Cueline suggests for each language, pinned — each one whose model card names a clear,
    /// permissive licence: ljspeech — public domain (the LJ Speech dataset, trained from scratch);
    /// gosia, thorsten, davefx — CC0; siwis — CC-BY 4.0. (en_US-amy-medium, the earlier English
    /// default, was dropped: its card says only "License: See URL".) At the pinned revision every one of
    /// them but ljspeech was fine-tuned from the Lessac voice, which the install and the voice choices say.
    /// </summary>
    public static IReadOnlyList<PinnedVoice> Pinned { get; } =
    [
        new("en_US-ljspeech-high", "en/en_US/ljspeech/high",
            "5d4f08ba6a2a48c44592eed3ce56bf85e9de3dd4e20df90541ae68a8310c029a",
            "7e1f4634af596d83cca997fb7a931ba80b70f8a316a2655ee69c55365e0ace14",
            "289f7421072d689a3d91f6c632f486af46f9b8b04417536104a4ea667b8a394b")
        { Licence = "public domain", ModelSize = 114199011, ConfigSize = 4970, CardSize = 513 },
        new("pl_PL-gosia-medium", "pl/pl_PL/gosia/medium",
            "38f66464240ed74f186e6b7dc13c6e3b22e023426299f25c2b3cc9dfa9373fbc",
            "1aefb31a9d53ffe44a8163ff73ec833acb7a6253848f6bb0403d8a66f9c7510d",
            "6b4de033dfff0da758bbe4d438fd87fbd917ab843bdd83f591fa0f32b8eb5780")
        { Licence = "CC0", ModelSize = 63201294, ConfigSize = 4814, CardSize = 275 },
        new("de_DE-thorsten-medium", "de/de_DE/thorsten/medium",
            "7e64762d8e5118bb578f2eea6207e1a35a8e0c30595010b666f983fc87bb7819",
            "974adee790533adb273a1ac88f49027d2a1b8f0f2cf4905954a4791e79264e85",
            "5196b5ab0794e6056263a1f37c18bec407b61ac187529bee29d1c366871e5c9e")
        { Licence = "CC0", ModelSize = 63201294, ConfigSize = 4819, CardSize = 285 },
        new("fr_FR-siwis-medium", "fr/fr_FR/siwis/medium",
            "641d1ab097da2b81128c076810edb052b385decc8be3381814802a64a73baf99",
            "39479916c2db192b5ac9764daddd0c744d83e023ad890c6976c0633ae4df8959",
            "bd8b8d079d4d3d2c4cc20345889bbcd586d72f021a132f93357a763eb5232cce")
        { Licence = "CC BY 4.0", ModelSize = 63201294, ConfigSize = 4875, CardSize = 284 },
        new("es_ES-davefx-medium", "es/es_ES/davefx/medium",
            "6658b03b1a6c316ee4c265a9896abc1393353c2d9e1bca7d66c2c442e222a917",
            "0e0dda87c732f6f38771ff274a6380d9252f327dca77aa2963d5fbdf9ec54842",
            "420703b5d8ea239b729f13d83f31eea9bae5fcb89447de23ebc94aa8a4768f95")
        { Licence = "CC0", ModelSize = 63201294, ConfigSize = 4817, CardSize = 276 },
    ];

    /// <summary>The operating system as <see cref="PiperTool"/> names it.</summary>
    public static OSPlatform Platform(HostOs os) => os switch
    {
        HostOs.Windows => OSPlatform.Windows,
        HostOs.MacOS => OSPlatform.OSX,
        _ => OSPlatform.Linux,
    };

    /// <summary>Where Cueline keeps Piper on <paramref name="machine"/>, or <c>null</c>.</summary>
    public static string? Home(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return PiperTool.Home(machine.Environment, Platform(machine.Os));
    }

    /// <summary>The program Cueline installed on <paramref name="machine"/>, or <c>null</c>.</summary>
    public static string? Installed(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return PiperTool.Installed(Home(machine), Platform(machine.Os));
    }

    /// <summary>The ready-built program for this machine, or <c>null</c> where there is none that works.</summary>
    public static PiperBuild? BuildFor(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return Builds.GetValueOrDefault((machine.Os, machine.Architecture));
    }

    /// <summary>What to do by hand where there is no ready-built program to install.</summary>
    public static string Manual(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return machine.Os == HostOs.MacOS
            ? "The ready-built macOS programs of Piper's last release lack the libraries they need, so " +
              "Cueline does not install one. Install the Python package instead — it is GPL-3.0, from " +
              "github.com/OHF-Voice/piper1-gpl:\n  pipx install piper-tts      (or: pip install piper-tts)"
            : $"Piper's last release has no ready-built program for {machine.Os} on {machine.Architecture}. " +
              "Install the Python package instead — it is GPL-3.0, from github.com/OHF-Voice/piper1-gpl:\n" +
              "  pipx install piper-tts      (or: pip install piper-tts)";
    }

    /// <summary>
    /// Installs the program, unless it is there, and every voice in <paramref name="voices"/> that is
    /// not — saying first what each thing is, its licence, where it comes from and where it goes.
    /// <paramref name="dryRun"/> says all of that and downloads nothing.
    /// </summary>
    public static async Task<int> InstallAsync(
        IMachine machine,
        IReadOnlyList<string> voices,
        TextWriter output,
        bool dryRun = false,
        HttpClient? http = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(voices);
        ArgumentNullException.ThrowIfNull(output);

        http ??= VerifiedDownload.Client;

        output.WriteLine(Purpose);
        output.WriteLine(Licences);
        output.WriteLine();

        var home = Home(machine) ?? throw new CuelineException(
            $"There is nowhere to put Piper: the environment names no folder for this user. Set {PiperTool.HomeVariable} to one.");

        var program = await ProgramAsync(machine, home, output, dryRun, http, cancellationToken);

        foreach (var voice in voices)
            await VoiceAsync(home, voice, output, dryRun, http, cancellationToken);

        if (dryRun)
        {
            output.WriteLine();
            output.WriteLine("--dry-run: nothing was downloaded.");

            return 0;
        }

        output.WriteLine();

        if (program is null)
        {
            output.WriteLine(voices.Count == 0
                ? "Piper itself still has to be installed — see above."
                : "The voices are in place; Piper itself still has to be installed — see above.");

            return 1;
        }

        output.WriteLine("Ready. The built-in \"piper\" engine finds both by itself — no PATH to edit, nothing to add under \"engines\":");
        var example = voices.Count > 0 ? voices[0] : DefaultVoice;

        output.WriteLine($"  \"voices\": {{ \"{example.Split('_', '-')[0]}\": {{ \"engine\": \"piper\", \"voice\": \"{example}\" }} }}");
        output.WriteLine("Hear it: cueline voices --sample <language>");

        return 0;
    }

    /// <summary>The program: found, installed, or — where none can be — what to do by hand. <c>null</c> when it is not there.</summary>
    private static async Task<string?> ProgramAsync(
        IMachine machine, string home, TextWriter output, bool dryRun, HttpClient http, CancellationToken cancellationToken)
    {
        var os = Platform(machine.Os);

        if (PiperTool.Installed(home, os) is { } installed)
        {
            output.WriteLine($"piper {PiperTool.Release} is already installed: {installed}");

            return installed;
        }

        if (BuildFor(machine) is not { } build)
        {
            if (await machine.StartsAsync("piper"))
            {
                output.WriteLine($"piper is on the PATH{(machine.Which("piper") is { } where ? $": {where}" : string.Empty)}. Using that one.");

                return "piper";
            }

            output.WriteLine(Manual(machine));

            return null;
        }

        var target = PiperTool.ReleaseFolder(home);

        output.WriteLine($"Downloading Piper {PiperTool.Release} ({VerifiedDownload.Megabytes(build.Size)}):");
        output.WriteLine($"  {build.Url}");
        output.WriteLine($"  SHA-256 must be {build.Sha256}");
        output.WriteLine($"It lands in {target}");

        if (dryRun)
            return null;

        Directory.CreateDirectory(home);

        var archive = Path.Combine(home, build.Asset + ".part");
        var unpacking = target + ".part";

        try
        {
            await VerifiedDownload.DownloadAsync(http, build.Url, archive, build.Sha256, "sha256", build.Size, cancellationToken);

            if (Directory.Exists(unpacking))
                Directory.Delete(unpacking, recursive: true);

            Directory.CreateDirectory(unpacking);
            await UnpackAsync(archive, build.Asset, unpacking, cancellationToken);

            if (!File.Exists(PiperTool.ProgramIn(unpacking, os)))
                throw new CuelineException($"{build.Asset} did not hold the program where it should ({Path.GetRelativePath(unpacking, PiperTool.ProgramIn(unpacking, os))}); nothing was installed.");

            await File.WriteAllTextAsync(Path.Combine(unpacking, "SOURCE.txt"), Source(build), cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(unpacking, PiperTool.CompleteMarker), string.Empty, cancellationToken);

            if (Directory.Exists(target))
                Directory.Delete(target, recursive: true);

            Directory.Move(unpacking, target);
        }
        finally
        {
            if (File.Exists(archive))
                File.Delete(archive);

            if (Directory.Exists(unpacking))
                Directory.Delete(unpacking, recursive: true);
        }

        var program = PiperTool.Executable(home, os);

        output.WriteLine($"Installed and checked: {program}");

        return program;
    }

    /// <summary>What was installed, from where, checked how and under which licences — kept beside the program.</summary>
    private static string Source(PiperBuild build) =>
        $"""
        Piper {PiperTool.Release}, installed by 'cueline install piper'.

        Downloaded from: {build.Url}
        SHA-256:         {build.Sha256} (pinned in Cueline, checked before unpacking)

        Licences:
          Piper           MIT                 https://github.com/rhasspy/piper/blob/master/LICENSE.md
          espeak-ng       GPL-3.0-or-later    https://github.com/espeak-ng/espeak-ng (libespeak-ng, espeak-ng-data)
          piper-phonemize MIT                 https://github.com/rhasspy/piper-phonemize
          ONNX Runtime    MIT                 https://github.com/microsoft/onnxruntime

        espeak-ng's source is at https://github.com/rhasspy/espeak-ng, the fork this build was made from.
        """;
}
