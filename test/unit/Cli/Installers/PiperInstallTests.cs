using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline install piper</c>: the free voice in one command, every file checked before it is used,
/// and the built-in engine finding what was installed by itself. No test here reaches the network
/// except the last, which runs only when <c>CUELINE_NETWORK_TESTS</c> is set.
/// </summary>
public sealed class PiperInstallTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private string Home => Path.Combine(root, "piper-home");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: Piper's voices may be downloaded on one condition — that every file is checked.
    /// A file whose hash is not the pinned one must be deleted and nothing installed, so a tampered or
    /// truncated model can never be taken for a voice.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_voice_that_does_not_match_its_pinned_hash_is_deleted_and_nothing_is_installed()
    {
        var machine = Machine(HostOs.MacOS);
        var http = new RoutedHttp();
        var pinned = Piper.Pinned.Single(p => p.Name == "pl_PL-gosia-medium");

        machine.Starting.Add("piper");

        foreach (var file in pinned.Files)
            http.Serve($"{Piper.VoicesRepository}/resolve/{Piper.PinnedRevision}/{file.Path}", Encoding.UTF8.GetBytes("not the real " + file.SavedAs));

        var error = await Assert.ThrowsAsync<CuelineException>(
            () => Piper.InstallAsync(machine, ["pl_PL-gosia-medium"], new StringWriter(), http: http.Client, cancellationToken: Ct));

        Assert.Contains("not the one expected", error.Message);
        Assert.Contains("deleted", error.Message);

        var voices = PiperTool.VoicesFolder(Home);

        Assert.True(!Directory.Exists(voices) || Directory.GetFiles(voices).Length == 0, "Something was left in the voices folder.");
        Assert.Null(PiperTool.Model(Home, "pl_PL-gosia-medium"));
    }

    /// <summary>
    /// Why: the program is pinned by SHA-256 in the code, because its release publishes no checksums.
    /// An archive that does not match must not be unpacked, and no half-installed program may be left
    /// for the engine to find.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_program_archive_that_does_not_match_its_pinned_hash_is_never_unpacked()
    {
        var machine = Machine(HostOs.Linux);
        var http = new RoutedHttp();
        var build = Piper.BuildFor(machine)!;

        http.Serve(build.Url, new byte[1024]);

        await Assert.ThrowsAsync<CuelineException>(() => Piper.InstallAsync(machine, [], new StringWriter(), http: http.Client, cancellationToken: Ct));

        Assert.False(Directory.Exists(PiperTool.ReleaseFolder(Home)));
        Assert.Empty(Directory.GetFiles(Home, "*", SearchOption.AllDirectories));
        Assert.Null(Piper.Installed(machine));
    }

    /// <summary>
    /// Why: a voice Cueline does not pin is checked against what Hugging Face's own API says, at one
    /// revision — the LFS SHA-256 of the model, git's SHA-1 of the small files. Installed, it is
    /// announced with the licence its model card names, and the card is kept beside it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Any_other_voice_is_checked_against_the_hashes_hugging_face_gives_and_its_licence_is_shown()
    {
        var machine = Machine(HostOs.MacOS);
        var http = new RoutedHttp();
        var revision = new string('a', 40);
        var model = Encoding.UTF8.GetBytes("fake onnx model");
        var config = Encoding.UTF8.GetBytes("{ \"audio\": {} }");
        var card = Encoding.UTF8.GetBytes("# Model card\n\n## License\n\n[Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0)\n");
        const string folder = "pl/pl_PL/bass/high";

        machine.Starting.Add("piper");
        http.Serve(Piper.VoicesApi, $$"""{ "id": "rhasspy/piper-voices", "sha": "{{revision}}" }""");
        http.Serve($"{Piper.VoicesRepository}/resolve/{revision}/voices.json",
            $$"""{ "pl_PL-bass-high": { "files": { "{{folder}}/pl_PL-bass-high.onnx": {}, "{{folder}}/pl_PL-bass-high.onnx.json": {}, "{{folder}}/MODEL_CARD": {} } } }""");
        http.Serve($"{Piper.VoicesApi}/tree/{revision}/{folder}", $$"""
            [
              { "type": "file", "path": "{{folder}}/MODEL_CARD", "oid": "{{GitSha1(card)}}" },
              { "type": "file", "path": "{{folder}}/pl_PL-bass-high.onnx", "oid": "{{new string('0', 40)}}", "lfs": { "oid": "{{Sha256(model)}}" } },
              { "type": "file", "path": "{{folder}}/pl_PL-bass-high.onnx.json", "oid": "{{GitSha1(config)}}" }
            ]
            """);
        http.Serve($"{Piper.VoicesRepository}/resolve/{revision}/{folder}/pl_PL-bass-high.onnx", model);
        http.Serve($"{Piper.VoicesRepository}/resolve/{revision}/{folder}/pl_PL-bass-high.onnx.json", config);
        http.Serve($"{Piper.VoicesRepository}/resolve/{revision}/{folder}/MODEL_CARD", card);

        var output = new StringWriter();
        var exit = await Piper.InstallAsync(machine, ["pl_PL-bass-high"], output, http: http.Client, cancellationToken: Ct);

        Assert.Equal(0, exit);
        Assert.Equal(Path.Combine(PiperTool.VoicesFolder(Home), "pl_PL-bass-high.onnx"), PiperTool.Model(Home, "pl_PL-bass-high"));
        Assert.True(File.Exists(Path.Combine(PiperTool.VoicesFolder(Home), "pl_PL-bass-high.MODEL_CARD.md")));
        Assert.Contains("licence: [Apache 2.0]", output.ToString());
        Assert.Contains($"SHA-256 {Sha256(model)}", output.ToString());
        Assert.Contains($"git SHA-1 {GitSha1(config)}", output.ToString());

        // And a small file that does not match git's hash is refused just the same.
        var tampered = new RoutedHttp();

        foreach (var (url, body) in http.Routes.Where(r => !r.Key.EndsWith(".onnx.json", StringComparison.Ordinal)))
            tampered.Serve(url, body);

        tampered.Serve($"{Piper.VoicesRepository}/resolve/{revision}/{folder}/pl_PL-bass-high.onnx.json", Encoding.UTF8.GetBytes("{ \"evil\": 1 }"));
        Directory.Delete(PiperTool.VoicesFolder(Home), recursive: true);

        await Assert.ThrowsAsync<CuelineException>(() => Piper.InstallAsync(machine, ["pl_PL-bass-high"], new StringWriter(), http: tampered.Client, cancellationToken: Ct));
        Assert.Null(PiperTool.Model(Home, "pl_PL-bass-high"));
    }

    /// <summary>
    /// Why: HTTPS only. A download that is redirected to plain HTTP is refused
    /// before a byte of it is written.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_download_redirected_away_from_https_is_refused()
    {
        var machine = Machine(HostOs.MacOS);
        var http = new RoutedHttp { LandOn = "http://mirror.example.com/file" };

        machine.Starting.Add("piper");

        foreach (var file in Piper.Pinned[0].Files)
            http.Serve($"{Piper.VoicesRepository}/resolve/{Piper.PinnedRevision}/{file.Path}", [1, 2, 3]);

        var error = await Assert.ThrowsAsync<CuelineException>(
            () => Piper.InstallAsync(machine, [Piper.Pinned[0].Name], new StringWriter(), http: http.Client, cancellationToken: Ct));

        Assert.Contains("not HTTPS", error.Message);
        Assert.False(Directory.Exists(PiperTool.VoicesFolder(Home)) && Directory.GetFiles(PiperTool.VoicesFolder(Home)).Length > 0);
    }

    /// <summary>
    /// Why: "first film without an account, a card or manual pip install" means no PATH to edit and no
    /// path to write into cueline.json. The built-in engine has to run the program Cueline installed and
    /// read a voice named like en_US-ljspeech-high from the installed voices — while a voice the project
    /// keeps itself, a voice written as a file, and a project's own piper command stay exactly as they were.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_built_in_engine_runs_what_was_installed_and_leaves_everything_else_alone()
    {
        var os = PiperTool.ThisOs;
        var program = FakeInstall(os);
        var voices = PiperTool.VoicesFolder(Home);
        var project = Path.Combine(root, "project");

        Directory.CreateDirectory(voices);
        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(voices, "en_US-ljspeech-high.onnx"), "model");
        File.WriteAllText(Path.Combine(voices, "en_US-ljspeech-high.onnx.json"), "{}");
        File.WriteAllText(Path.Combine(voices, "pl_PL-gosia-medium.onnx"), "model");
        File.WriteAllText(Path.Combine(voices, "pl_PL-gosia-medium.onnx.json"), "{}");
        File.WriteAllText(Path.Combine(project, "pl_PL-gosia-medium.onnx"), "the project's own");

        Assert.Equal((program, Path.Combine(voices, "en_US-ljspeech-high.onnx")), PiperTool.Resolve("piper", "en_US-ljspeech-high", project, Home));
        Assert.Equal((program, "pl_PL-gosia-medium"), PiperTool.Resolve("piper", "pl_PL-gosia-medium", project, Home));
        Assert.Equal((program, "voices/en.onnx"), PiperTool.Resolve("piper", "voices/en.onnx", project, Home));
        Assert.Equal(("piper", "en_US-ljspeech-high"), PiperTool.Resolve("piper", "en_US-ljspeech-high", project, Path.Combine(root, "nothing")));

        Assert.True(new ProjectConfig().ForRendering(project).EngineFor("piper").FindsInstalledPiper);

        var own = new ProjectConfig
        {
            Engines = new() { ["piper"] = new EngineEntry("tools/piper/piper", ["--model", "{voice}", "--output_file", "{out}"], "wav") },
        };

        Assert.False(own.ForRendering(project).EngineFor("piper").FindsInstalledPiper);
    }

    /// <summary>
    /// Why: doctor --fix has to offer the install when Piper is missing — one fix for the program and
    /// the project's voices together, which --fix can run — and, with the program there, name a voice
    /// that is not downloaded with the one command that downloads it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_offers_the_install_when_piper_or_its_voice_is_missing()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["en", "pl"], "voices": { "en": { "engine": "piper", "voice": "en_US-ljspeech-high" }, "pl": { "engine": "piper", "voice": "pl_PL-gosia-medium" } } }""");

        var bare = Machine(HostOs.Linux);
        var missing = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, missing, interactive: false), bare, fix: false);

        var text = missing.ToString();

        Assert.Contains("piper            MISSING", text);
        Assert.Contains($"run: {Doctor.InstallPiper}", text);
        Assert.Contains("voice model      MISSING — the Piper voice pl_PL-gosia-medium is not downloaded", text);
        Assert.Contains($"{Doctor.InstallPiper} brings it", text);
        Assert.Single(text.Split('\n'), l => l.Trim() == Doctor.InstallPiper);
        Assert.Contains("'cueline doctor --fix' runs the cueline install commands", text);

        FakeInstall(PiperTool.ThisOs == OSPlatform.Windows ? OSPlatform.Windows : OSPlatform.Linux);

        var installed = Machine(PiperTool.ThisOs == OSPlatform.Windows ? HostOs.Windows : HostOs.Linux);
        var voiceMissing = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, voiceMissing, interactive: false), installed, fix: false);

        Assert.Contains("(installed by cueline)", voiceMissing.ToString());
        Assert.Contains("run: cueline install piper --voice en_US-ljspeech-high", voiceMissing.ToString());
        Assert.Contains("run: cueline install piper --voice pl_PL-gosia-medium", voiceMissing.ToString());
    }

    /// <summary>
    /// Why: without --voice, install brings what the project reads — its Piper voices written as names,
    /// and Cueline's suggestion for a language with no voice yet — and never downloads a voice for a
    /// project that keeps its Piper voices as files of its own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Installs_the_voices_the_project_reads()
    {
        Assert.Equal([Piper.DefaultVoice], Piper.VoicesFor(null));

        var mixed = new RenderConfig
        {
            Languages = [Language.Parse("en"), Language.Parse("pl"), Language.Parse("de")],
            Voices = new Dictionary<Language, VoiceChoice>
            {
                [Language.Parse("en")] = new("piper", "en_US-ryan-high"),
                [Language.Parse("pl")] = new("azure", "pl-PL-AgnieszkaNeural"),
            },
        };

        Assert.Equal(["en_US-ryan-high", "de_DE-thorsten-medium"], Piper.VoicesFor(mixed));

        var files = new RenderConfig { Languages = [Language.Parse("pl")], Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = new("piper", "voices/pl.onnx") } };

        Assert.Empty(Piper.VoicesFor(files));

        var cloud = new RenderConfig { Languages = [Language.Parse("pl")], Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = new("azure", "pl-PL-AgnieszkaNeural") } };

        Assert.Equal(["pl_PL-gosia-medium"], Piper.VoicesFor(cloud));
    }

    /// <summary>
    /// Why: the licence shown on install is read from the voice's model card, which comes in two
    /// shapes — a "* License: CC0" line, or a "## License" heading. Both must be read, and a card that
    /// names none must say so rather than invent one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_licence_from_either_shape_of_model_card()
    {
        Assert.Equal("CC0", Piper.Licence("# Model card for gosia (medium)\n\n## Dataset\n\n* URL: https://example.com\n* License: CC0\n"));
        Assert.Equal("See URL", Piper.Licence("* License: See URL\r\n"));
        Assert.Equal("[Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0)", Piper.Licence("## License\n\n[Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0)\n"));
        Assert.Null(Piper.Licence("# Model card\n\nNothing about it.\n"));
    }

    /// <summary>
    /// Why: the small files of a voice are checked by git's SHA-1, which hashes a header and the file
    /// together. Computed any other way, every honest file would be refused — "hello\n" has to come out
    /// as git itself says it does.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Computes_git_hashes_the_way_git_does()
    {
        Directory.CreateDirectory(root);

        var file = Path.Combine(root, "hello.txt");

        await File.WriteAllBytesAsync(file, Encoding.ASCII.GetBytes("hello\n"), Ct);

        Assert.Equal("ce013625030ba8dba906f756967f9e9ca394464a", await Piper.HashAsync(file, "git-sha1", Ct));
        Assert.Equal("5891b5b522d5df086d0ff0b110fbd9d21bb4fc7163af34d08286a2e846f6be03", await Piper.HashAsync(file, "sha256", Ct));
    }

    /// <summary>
    /// Why: one real run of the whole thing — the pinned program and a pinned voice downloaded from
    /// GitHub and Hugging Face, checked, and made to speak — so a moved file or a changed hash is found
    /// by a test and not by a user. Only with CUELINE_NETWORK_TESTS set, because it downloads about 140 MB.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Really_downloads_piper_and_a_voice_and_speaks()
    {
        Assert.SkipWhen(
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUELINE_NETWORK_TESTS")),
            "Set CUELINE_NETWORK_TESTS to download Piper and a voice for real.");

        var machine = new RealMachineIn(Home);

        Assert.SkipWhen(Piper.BuildFor(machine) is null, "No ready-built Piper for this system.");

        Assert.Equal(0, await Piper.InstallAsync(machine, ["en_US-ljspeech-high"], new StringWriter(), cancellationToken: Ct));

        var wav = Path.Combine(root, "hello.wav");
        var start = new ProcessStartInfo(Piper.Installed(machine)!) { RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false };

        start.ArgumentList.Add("--model");
        start.ArgumentList.Add(PiperTool.Model(Home, "en_US-ljspeech-high")!);
        start.ArgumentList.Add("--output_file");
        start.ArgumentList.Add(wav);

        using var piper = Process.Start(start)!;

        await piper.StandardInput.WriteAsync("Hello.".AsMemory(), Ct);
        piper.StandardInput.Close();
        await piper.StandardError.ReadToEndAsync(Ct);
        await piper.WaitForExitAsync(Ct);

        Assert.Equal(0, piper.ExitCode);
        Assert.True(new FileInfo(wav).Length > 1000);
    }

    /// <summary>A program and the marker an install writes last, as an install would leave them.</summary>
    private string FakeInstall(OSPlatform os)
    {
        var program = PiperTool.Executable(Home, os);

        Directory.CreateDirectory(Path.GetDirectoryName(program)!);
        File.WriteAllText(program, string.Empty);
        File.WriteAllText(Path.Combine(PiperTool.ReleaseFolder(Home), PiperTool.CompleteMarker), string.Empty);

        return program;
    }

    private FakeMachine Machine(HostOs os)
    {
        Directory.CreateDirectory(Home);

        return new FakeMachine(os) { Variables = { [PiperTool.HomeVariable] = Home } };
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static string GitSha1(byte[] bytes)
        => Convert.ToHexString(SHA1.HashData([.. Encoding.ASCII.GetBytes($"blob {bytes.Length}\0"), .. bytes])).ToLowerInvariant();

    /// <summary>
    /// Why: a voice fine-tuned from Lessac shows "CC0", the licence of its own dataset, while the Lessac
    /// dataset is for research only. Whoever publishes a film has to read that when the voice is installed.
    /// </summary>
    [Fact]
    public async Task A_voice_that_comes_from_lessac_is_installed_with_a_warning()
    {
        const string Voice = "pl_PL-gosia-medium";
        var folder = PiperTool.VoicesFolder(Home);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, $"{Voice}.onnx"), "model", Ct);
        await File.WriteAllTextAsync(Path.Combine(folder, $"{Voice}.onnx.json"), "{}", Ct);
        await File.WriteAllTextAsync(
            Path.Combine(folder, $"{Voice}.MODEL_CARD.md"),
            "## Dataset\n\n* License: CC0\n\n## Training\n\nFinetuned from U.S. English lessac voice (medium quality).\n",
            Ct);

        var output = new StringWriter();
        await Piper.InstallAsync(new RealMachineIn(Home), [Voice], output, dryRun: true, new RoutedHttp().Client, Ct);

        Assert.Contains("licence: CC0", output.ToString());
        Assert.Contains("licensed for research only", output.ToString());
        Assert.Null(Piper.OriginWarning("## Dataset\n\n* License: public domain\n\n## Training\n\nTrained from scratch.\n"));
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>The real machine, with Piper's folder moved under the test's own.</summary>
    private sealed class RealMachineIn(string home) : IMachine
    {
        private readonly RealMachine real = new();

        public HostOs Os => real.Os;

        public Architecture Architecture => real.Architecture;

        public string? Environment(string name) => name == PiperTool.HomeVariable ? home : real.Environment(name);

        public string? Which(string program) => real.Which(program);

        public Task<bool> StartsAsync(string program) => real.StartsAsync(program);

        public bool FolderExists(string path) => real.FolderExists(path);

        public IEnumerable<string> Find(string folder, string pattern) => real.Find(folder, pattern);

        public Task<int> RunAsync(string program, IReadOnlyList<string> arguments) => real.RunAsync(program, arguments);
    }

    /// <summary>Answers each address with what it was given, and anything else with 404 — never the network.</summary>
    private sealed class RoutedHttp : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Routes { get; } = new(StringComparer.Ordinal);

        /// <summary>Where every response claims the request ended up, after redirects; the asked address when null.</summary>
        public string? LandOn { get; init; }

        public HttpClient Client => new(this);

        public void Serve(string url, byte[] body) => Routes[url] = body;

        public void Serve(string url, string json) => Routes[url] = Encoding.UTF8.GetBytes(json);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            var response = Routes.TryGetValue(url, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent([]) };

            response.RequestMessage = LandOn is null ? request : new HttpRequestMessage(request.Method, LandOn);

            return Task.FromResult(response);
        }
    }
}
