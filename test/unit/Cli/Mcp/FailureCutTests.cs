using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class FailureCutTests
{
    /// <summary>
    /// Why: a key cut in half by the length limit is no longer recognised, so cutting first would leave
    /// its beginning in failure.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Failure_json_hides_a_secret_before_it_cuts_a_long_message()
    {
        // The key starts just short of the limit.
        var message = string.Concat(Enumerable.Repeat("x ", (FailureFile.MessageLimit / 2) - 5))
            + "sk_0123456789abcdef0123456789abcdef" + string.Concat(Enumerable.Repeat(" y", 100));

        var failure = FailureFile.Describe(new InvalidOperationException(message), "a-story", "en", "record", screenshot: null);

        Assert.DoesNotContain("sk_0", failure.Message, StringComparison.Ordinal);
        Assert.EndsWith("…", failure.Message, StringComparison.Ordinal);
    }
}
