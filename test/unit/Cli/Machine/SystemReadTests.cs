using System.Security;

using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>A read of a Windows setting that may be refused.</summary>
public sealed class SystemReadTests
{
    /// <summary>
    /// Why: a sandbox refuses the registry with one of these three; each is "unknown", never a crash.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(typeof(SecurityException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    public void A_refused_read_is_reported_and_not_thrown(Type refusal)
    {
        var read = SystemRead.TryRead<string>(() => throw (Exception)Activator.CreateInstance(refusal)!, out var value);

        Assert.False(read);
        Assert.Null(value);
    }

    /// <summary>
    /// Why: a key that is simply not there was read all right, and any other failure is a fault that
    /// must not be passed off as a sandbox's refusal.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Nothing_there_is_a_successful_read_and_other_failures_pass_through()
    {
        Assert.True(SystemRead.TryRead<string?>(() => null, out var value));
        Assert.Null(value);
        Assert.Throws<InvalidOperationException>(() => SystemRead.TryRead<string>(() => throw new InvalidOperationException(), out _));
    }
}
