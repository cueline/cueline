using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class VoiceConfigTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: a built-in engine is chosen by name in "voices", with its settings beside the voice, and
    /// a user-secrets store by a plainly named "secretsId" — no "engines" block, no script, no magic
    /// string in an argument list. This is the shape the README documents.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_built_in_voices_their_settings_and_the_secrets_store_from_cueline_json()
    {
        var render = Load("""
            {
              "languages": ["en", "pl", "de"],
              "secretsId": "my-films",
              "voices": {
                "en": { "engine": "azure", "voice": "en-US-AvaNeural", "rate": "-8%", "style": "friendly" },
                "pl": { "engine": "elevenlabs", "voice": "Rachel", "model": "eleven_flash_v2_5" },
                "de": { "engine": "google", "voice": "de-DE-Neural2-F", "rate": "1.1" }
              }
            }
            """);

        Assert.Equal("my-films", render.SecretsId);
        Assert.Equal(new VoiceChoice("azure", "en-US-AvaNeural") { Rate = "-8%", Style = "friendly" }, render.Voices[Language.Parse("en")]);
        Assert.Equal(new VoiceChoice("elevenlabs", "Rachel") { Model = "eleven_flash_v2_5" }, render.Voices[Language.Parse("pl")]);
        Assert.Equal(new VoiceChoice("google", "de-DE-Neural2-F") { Rate = "1.1" }, render.Voices[Language.Parse("de")]);
        Assert.IsType<GoogleSpeechEngine>(CloudEngines.For(render)("google"));
    }

    /// <summary>
    /// Why: projects that reach Azure through their own script define "engines.azure". That entry has
    /// to keep winning over the built-in service — upgrading Cueline must not silently change how an
    /// existing project's narration is made.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_project_s_own_engine_of_the_same_name_still_wins()
    {
        var render = Load("""
            {
              "voices": { "en": { "engine": "azure", "voice": "en-US-AvaNeural" } },
              "engines": { "azure": { "command": "powershell", "args": ["-File", "x.ps1", "-Out", "{out}"], "extension": "mp3" } }
            }
            """);

        Assert.IsType<ProcessEngine>(CloudEngines.For(render)("azure"));
        Assert.IsType<AzureSpeechEngine>(CloudEngines.For(new RenderConfig())("azure"));
    }

    /// <summary>
    /// Why: a "rate" on a voice read by a program would be dropped without a word and the narrator
    /// would come out at the old pace. Refused when the file is read, with the setting named.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_settings_an_engine_would_ignore()
    {
        var onPiper = Assert.Throws<ProjectConfigException>(() => Load("""
            { "voices": { "en": { "engine": "piper", "voice": "en_US-amy-medium", "rate": "-8%" } } }
            """));
        var styleOnGoogle = Assert.Throws<ProjectConfigException>(() => Load("""
            { "voices": { "en": { "engine": "google", "voice": "en-US-Neural2-F", "style": "cheerful" } } }
            """));
        var badRate = Assert.Throws<ProjectConfigException>(() => Load("""
            { "voices": { "en": { "engine": "azure", "voice": "en-US-AvaNeural", "rate": "slowly" } } }
            """));
        var tooFast = Assert.Throws<ProjectConfigException>(() => Load("""
            { "voices": { "en": { "engine": "elevenlabs", "voice": "Rachel", "rate": "+50%" } } }
            """));

        Assert.Contains("\"rate\"", onPiper.Message);
        Assert.Contains("voices.en", styleOnGoogle.Message);
        Assert.Contains("'slowly'", badRate.Message);
        Assert.Contains("elevenlabs", tooFast.Message);
    }

    /// <summary>
    /// Why: the speech cache is what keeps paid services cheap. A voice with no settings must key
    /// exactly as before settings existed — every clip already in a project's cache stays valid —
    /// while a different rate, style or model is a different clip and must never be served in place
    /// of the old one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keys_a_plain_voice_as_before_and_a_voice_with_settings_apart()
    {
        const string text = "Open the list.";

        var plain = new VoiceChoice("azure", "en-US-AvaNeural");
        var slower = plain with { Rate = "-8%" };
        var styled = plain with { Rate = "-8%", Style = "cheerful" };

        Assert.Equal(SpeechKey.For(text, "azure", "en-US-AvaNeural", "en"), SpeechKey.For(text, plain.Engine, plain.CacheVoice, "en"));
        Assert.NotEqual(SpeechKey.For(text, "azure", plain.CacheVoice, "en"), SpeechKey.For(text, "azure", slower.CacheVoice, "en"));
        Assert.NotEqual(SpeechKey.For(text, "azure", slower.CacheVoice, "en"), SpeechKey.For(text, "azure", styled.CacheVoice, "en"));
    }

    /// <summary>
    /// Why: keys are looked for only when a sentence has to be said. A film whose every clip is
    /// already cached — a teammate's shared cache, a CI machine — must render with no key at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_cached_clip_needs_no_key()
    {
        var cache = new SpeechCache(Path.Combine(root, "cache"));
        var voice = new VoiceChoice("azure", "en-US-AvaNeural") { Rate = "-8%" };
        var clip = Path.Combine(root, "clip.mp3");

        Directory.CreateDirectory(root);
        File.WriteAllText(clip, "audio");
        cache.Add(SpeechKey.For("Open the list.", "azure", voice.CacheVoice, "en"), "mp3", clip, 1200);

        var config = new RenderConfig
        {
            Languages = [Language.Parse("en")],
            Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = voice },
            CacheDirectory = Path.Combine(root, "cache"),
            SecretsId = "cueline-tests-store-that-does-not-exist",
        };

        var steps = new StepsDocument(
            Json.FormatVersion, "story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Story" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["Open the list."]) })]);

        var engines = CloudEngines.For(config);
        var result = await new Narrator(config, engines, cache: cache).SpeakAsync(steps, Path.Combine(root, "out"), Ct);

        Assert.Equal(1, result.Cached);
        Assert.Equal(0, result.Spoken);
    }

    /// <summary>
    /// Why: "cueline voices --sample pl --engine azure --voice pl-PL-MarekNeural" exists so a voice
    /// can be heard before it is written into cueline.json. The command line replaces the project's
    /// choice; the project's settings for another engine are not carried over to it; and a sample
    /// already said is not paid for again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_a_sample_in_a_voice_from_the_command_line_once()
    {
        var render = new RenderConfig
        {
            Languages = [Language.Parse("pl")],
            Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = new("elevenlabs", "Rachel") { Model = "eleven_v3" } },
        };

        var choice = Voices.Choice(render, Language.Parse("pl"), "azure", "pl-PL-MarekNeural", rate: null);
        var engine = new WritingEngine();

        var first = await Voices.SampleAsync(render, choice, Language.Parse("pl"), Path.Combine(root, "samples"), _ => engine);
        var second = await Voices.SampleAsync(render, choice, Language.Parse("pl"), Path.Combine(root, "samples"), _ => engine);

        Assert.Equal(new VoiceChoice("azure", "pl-PL-MarekNeural"), choice);
        Assert.Equal(first, second);
        Assert.True(File.Exists(first));
        Assert.Equal(1, engine.Spoken);
        Assert.Contains("Dzień dobry", engine.LastText);
    }

    /// <summary>
    /// Why: one name per key, used everywhere. The environment wins; otherwise the store "secretsId"
    /// names is read, then the store called "cueline".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_keys_in_the_environment_then_the_named_store_then_the_cueline_store()
    {
        var stores = Path.Combine(root, "UserSecrets");

        Write(stores, "cueline", """{ "CUELINE_ELEVENLABS_API_KEY": "from-cueline-store", "CUELINE_AZURE_SPEECH_REGION": "eastus" }""");
        Write(stores, "app-id", "﻿" + """{ "CUELINE_AZURE_SPEECH_REGION": "westeurope" }""");

        var environment = new Dictionary<string, string> { ["CUELINE_GOOGLE_TTS_API_KEY"] = "from-env" };
        var secrets = new SpeechSecrets("app-id", n => environment.GetValueOrDefault(n), stores);

        Assert.Equal("from-env", secrets.Find(Secret.GoogleKey));
        Assert.Equal("from-cueline-store", secrets.Find(Secret.ElevenLabsKey));
        Assert.Equal("westeurope", secrets.Find(Secret.AzureRegion));
        Assert.Null(new SpeechSecrets(null, _ => null, stores).Find(Secret.AzureKey));
    }

    private RenderConfig Load(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);

        return ProjectConfig.Load(root).ForRendering(root);
    }

    private static void Write(string stores, string id, string json)
    {
        Directory.CreateDirectory(Path.Combine(stores, id));
        File.WriteAllText(Path.Combine(stores, id, "secrets.json"), json);
    }

    private sealed class WritingEngine : ISpeechEngine
    {
        public int Spoken { get; private set; }

        public string LastText { get; private set; } = string.Empty;

        public string Extension => "mp3";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        {
            Spoken++;
            LastText = text;
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }
}
