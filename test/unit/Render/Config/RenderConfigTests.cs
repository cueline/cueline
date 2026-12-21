using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class RenderConfigTests
{
    /// <summary>Nothing configured still gets a voice, or the first film would need an account.</summary>
    [Fact]
    public void Knows_piper_without_being_told()
        => Assert.Equal("piper", new ProjectConfig().ForRendering(Root).EngineFor("piper").Command);

    /// <summary>
    /// Redefining a built-in engine is the point, not an edge case: a project pointing piper at its
    /// own copy, or adding the arguments a particular build needs, is the ordinary way to use this.
    /// Until it was tried on a machine that needed it, doing so crashed with nothing but "an item
    /// with the same key has already been added".
    /// </summary>
    [Fact]
    public void Lets_a_project_redefine_an_engine_it_already_knows()
    {
        var config = new ProjectConfig
        {
            Engines = new Dictionary<string, EngineEntry>
            {
                ["piper"] = new("/opt/piper/piper", ["--model", "{voice}", "--output_file", "{out}"], "wav"),
            },
        };

        Assert.Equal("/opt/piper/piper", config.ForRendering(Root).EngineFor("piper").Command);
    }

    [Fact]
    public void Keeps_the_built_in_engines_a_project_did_not_mention()
    {
        var config = new ProjectConfig
        {
            Engines = new Dictionary<string, EngineEntry>
            {
                ["azure"] = new("curl", [], "mp3"),
            },
        };

        var engines = config.ForRendering(Root).Engines;

        Assert.Equal(["azure", "piper"], engines.Keys.Order());
    }

    /// <summary>
    /// Paths are resolved against the project, never against wherever the command was typed. Left to
    /// the working directory, the same command run from one folder up misses the cache and pays to
    /// say everything a second time.
    /// </summary>
    [Fact]
    public void Resolves_the_cache_against_the_project()
    {
        var config = new ProjectConfig { CacheDirectory = Path.Combine("..", "shared") };

        var resolved = config.ForRendering(Root).CacheDirectory;

        Assert.Equal(Path.GetFullPath(Path.Combine(Root, "..", "shared")), resolved);
    }

    /// <summary>
    /// Why: the layout keeps a project's spoken clips in its own .cueline/cache/speech when
    /// cueline.json says nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_the_cache_in_the_project_when_a_project_says_nothing()
    {
        var render = new ProjectConfig().ForRendering(Root);

        Assert.Equal(Path.Combine(Root, ".cueline", "cache", "speech"), render.CacheDirectory);
    }

    [Fact]
    public void Says_plainly_when_an_engine_is_not_defined()
    {
        var error = Assert.Throws<RenderException>(() => new ProjectConfig().ForRendering(Root).EngineFor("azure"));

        Assert.Contains("piper", error.Message);
    }

    private static string Root => Path.Combine(Path.GetTempPath(), "cueline-project");
}
