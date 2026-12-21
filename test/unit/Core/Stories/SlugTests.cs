namespace Cueline.Tests;

public sealed class SlugTests
{
    [Theory]
    [InlineData("AddCustomer", "add-customer")]
    [InlineData("HowToAddACustomer", "how-to-add-a-customer")]
    [InlineData("AddHttpHeader", "add-http-header")]
    [InlineData("AddHTTPHeader", "add-http-header")]
    [InlineData("Set010", "set-010")]
    [InlineData("Export2Pdf", "export-2-pdf")]
    [InlineData("Login", "login")]
    public void Splits_words_by_the_shape_of_the_name(string name, string expected)
        => Assert.Equal(expected, Slug.From(name));

    [Theory]
    [InlineData("AddCustomerScenario", "add-customer")]
    [InlineData("AddCustomerStory", "add-customer")]
    [InlineData("AddCustomerTests", "add-customer")]
    [InlineData("AddCustomerTest", "add-customer")]
    public void Drops_the_word_people_add_to_satisfy_a_naming_convention(string name, string expected)
        => Assert.Equal(expected, Slug.From(name));

    /// <summary>A class genuinely called Test keeps its name rather than slugging to nothing.</summary>
    [Fact]
    public void Keeps_a_name_that_is_nothing_but_noise()
        => Assert.Equal("test", Slug.From("Test"));

    [Fact]
    public void Refuses_an_empty_name()
        => Assert.Throws<ArgumentException>(() => Slug.From("   "));
}
