namespace Cueline.Tests;

/// <summary>How many stretches of a story hurry off camera at once — counted, so a nested part does not hand the tempo back early.</summary>
public sealed class HurryCountTests
{
    /// <summary>Why: a part played off camera inside another must not end the outer stretch's hurry when it ends.</summary>
    [Fact]
    public void A_nested_stretch_does_not_end_the_outer_one()
    {
        var count = new HurryCount();

        using var outer = count.Begin();
        var inner = count.Begin();

        inner.Dispose();

        Assert.True(count.IsHurrying);
    }

    /// <summary>Why: a stretch disposed twice must count once, or the tempo comes back while another stretch still hurries.</summary>
    [Fact]
    public void A_stretch_ends_once_however_often_it_is_disposed()
    {
        var count = new HurryCount();
        var outer = count.Begin();
        var inner = count.Begin();

        inner.Dispose();
        inner.Dispose();

        Assert.True(count.IsHurrying);

        outer.Dispose();

        Assert.False(count.IsHurrying);
    }

    /// <summary>Why: stretches begin and end on several threads at once; the count must come back to none.</summary>
    [Fact]
    public async Task Begun_and_ended_across_threads_it_comes_back_to_none()
    {
        var count = new HurryCount();

        await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 1000; i++)
                count.Begin().Dispose();
        })));

        Assert.False(count.IsHurrying);
    }
}
