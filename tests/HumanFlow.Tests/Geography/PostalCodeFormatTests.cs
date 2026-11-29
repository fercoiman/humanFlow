using HumanFlow.Domain.Geography;

namespace HumanFlow.Tests.Geography;

public sealed class PostalCodeFormatTests
{
    [Theory]
    [InlineData("AR", "C1426", "C1426")]
    [InlineData("AR", "c 1426", "C1426")]
    [InlineData("AR", "C1426abc", "C1426ABC")]
    [InlineData("CL", "8320000", "8320000")]
    [InlineData("UY", "11000", "11000")]
    [InlineData("PE", "lima 01", "LIMA 01")]
    [InlineData(null, "12345", "12345")]
    public void valid_codes_are_normalized(string? iso, string input, string expected)
    {
        Assert.True(PostalCodeFormat.TryNormalize(input, iso, out var normalized, out var error));
        Assert.Equal(expected, normalized);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("AR", "1426")]
    [InlineData("AR", "1655")]
    [InlineData("AR", "C14260")]
    [InlineData("AR", "C1426AB")]
    [InlineData("CL", "832000")]
    [InlineData("UY", "C1100")]
    [InlineData("PE", "1")]
    [InlineData("PE", "12345#")]
    public void invalid_codes_are_rejected_with_message(string iso, string input)
    {
        Assert.False(PostalCodeFormat.TryNormalize(input, iso, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void empty_code_is_allowed_and_normalized_to_null(string? input)
    {
        Assert.True(PostalCodeFormat.TryNormalize(input, "AR", out var normalized, out var error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Fact]
    public void iso_code_is_case_insensitive()
    {
        Assert.True(PostalCodeFormat.TryNormalize("x5000", "ar", out var normalized, out _));
        Assert.Equal("X5000", normalized);
    }
}
