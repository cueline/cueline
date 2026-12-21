namespace Cueline.Tests;

/// <summary><see cref="InsetPositions"/>: the name each inset position goes into steps.json under.</summary>
public sealed class InsetPositionsTests
{
    /// <summary>
    /// Why: the name is what steps.json carries and the renderer reads back; a position written under
    /// another name lands the picture in another corner of the film.
    /// </summary>
    [Theory]
    [InlineData(InsetPosition.TopRight, "top-right")]
    [InlineData(InsetPosition.TopLeft, "top-left")]
    [InlineData(InsetPosition.BottomRight, "bottom-right")]
    [InlineData(InsetPosition.BottomLeft, "bottom-left")]
    [InlineData(InsetPosition.Left, "left")]
    [InlineData(InsetPosition.Right, "right")]
    public void Every_position_has_the_name_the_contract_uses(InsetPosition position, string name)
        => Assert.Equal(name, InsetPositions.Name(position));

    [Fact]
    public void A_position_that_is_not_one_is_refused_by_name()
    {
        var thrown = Assert.Throws<CuelineException>(() => InsetPositions.Name((InsetPosition)99));

        Assert.Contains("'99'", thrown.Message, StringComparison.Ordinal);
    }
}
