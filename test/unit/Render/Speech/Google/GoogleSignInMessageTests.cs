using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>What a failed Google sign-in says about the credential it was given.</summary>
public sealed class GoogleSignInMessageTests
{
    /// <summary>
    /// Why: the variable is sometimes given a key instead of a path, and an error message lands in CI logs.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_message_never_contains_what_the_variable_holds()
    {
        const string value = "made-up-value-0123456789";
        var engine = new GoogleSpeechEngine(
            FakeHttp.Secrets(new() { ["GOOGLE_APPLICATION_CREDENTIALS"] = value }), new FakeHttp().Client, FakeHttp.NoWait());

        var error = await Assert.ThrowsAsync<RenderException>(
            () => engine.ListVoicesAsync(null, TestContext.Current.CancellationToken));

        Assert.Contains("GOOGLE_APPLICATION_CREDENTIALS", error.Message);
        Assert.DoesNotContain(value, error.Message);
    }
}
