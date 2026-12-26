using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class NarrationTagsTests
{
    /// <summary>
    /// Why: the film's tags speak of its narration only; a tag that calls the whole film AI-made would
    /// say that of a recording of a real application.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_narrated_film_is_tagged_for_its_narration_and_never_as_a_whole()
    {
        var tags = string.Join(' ', new Cutter(new CutOptions { Narrators = [new VoiceNarrator("piper", "a-voice")] }).Tags());
        var source = Directory.EnumerateFiles(Path.Combine(SourceTree.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText);

        Assert.Contains("ai_generated=narration", tags, StringComparison.Ordinal);
        Assert.All(source.Append(tags), text =>
        {
            Assert.DoesNotContain("digital_source_type", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("trainedAlgorithmicMedia", text, StringComparison.OrdinalIgnoreCase);
        });
    }
}
