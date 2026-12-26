using Cueline.Cli.Installers;

namespace Cueline.Tests;

public sealed class PinnedVoiceTests
{
    /// <summary>
    /// Why: a voice without a hash, a size or a licence of its own would be downloaded unchecked, or
    /// agreed to without knowing what it is; a branch in place of a commit moves.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_pinned_voice_can_be_checked_and_names_its_licence()
    {
        Assert.Matches("^[0-9a-f]{40}$", Piper.PinnedRevision);
        Assert.NotEmpty(Piper.Pinned);
        Assert.All(Piper.Pinned, voice =>
        {
            Assert.All(new[] { voice.Model, voice.Config, voice.Card }, hash => Assert.Matches("^[0-9a-f]{64}$", hash));
            Assert.True(voice.ModelSize > 0, voice.Name);
            Assert.False(string.IsNullOrWhiteSpace(voice.Licence), voice.Name);
        });
    }
}
