using LightPOS.Core.Pricing;
using Xunit;

namespace LightPOS.UnitTests.Pricing;

public sealed class PriceParserTests
{
    [Theory]
    [InlineData("1.50", 1.50)]
    [InlineData("1,50", 1.50)]
    [InlineData("1,5", 1.5)]
    [InlineData("1", 1)]
    [InlineData(" 3.99 ", 3.99)]
    [InlineData("0.01", 0.01)]
    [InlineData("150", 150)]
    [InlineData("999999999.99", 999999999.99)]
    public void Parse_AcceptsADotOrACommaAsDecimalSeparator(string text, decimal expected)
    {
        var result = PriceParser.Parse(text);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public void Parse_CommaPrice_IsNotAHundredfold()
    {
        // F3: the legacy product form stored "1,50" as 150.
        Assert.Equal(1.50m, PriceParser.Parse("1,50").Value);
    }

    [Theory]
    [InlineData(null, PriceError.Empty)]
    [InlineData("", PriceError.Empty)]
    [InlineData("   ", PriceError.Empty)]
    [InlineData("1,000.50", PriceError.InvalidFormat)]
    [InlineData("1.000,50", PriceError.InvalidFormat)]
    [InlineData("1 000", PriceError.InvalidFormat)]
    [InlineData("1'000", PriceError.InvalidFormat)]
    [InlineData("abc", PriceError.InvalidFormat)]
    [InlineData("1e3", PriceError.InvalidFormat)]
    [InlineData("+1", PriceError.InvalidFormat)]
    [InlineData(".5", PriceError.InvalidFormat)]
    [InlineData("1.", PriceError.InvalidFormat)]
    [InlineData("1.555", PriceError.TooManyDecimals)]
    [InlineData("1,000", PriceError.TooManyDecimals)]
    [InlineData("0", PriceError.NotPositive)]
    [InlineData("0,00", PriceError.NotPositive)]
    [InlineData("-1", PriceError.NotPositive)]
    [InlineData("-1,50", PriceError.NotPositive)]
    [InlineData("1000000000", PriceError.TooLarge)]
    public void Parse_RejectsInvalidInputWithAReason(string? text, PriceError expected)
    {
        var result = PriceParser.Parse(text);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error!.Reason);
        Assert.False(string.IsNullOrWhiteSpace(result.Error.Message));
    }

    [Fact]
    public void Format_UsesTwoDecimalsAndADot()
    {
        Assert.Equal("1.50", PriceParser.Format(1.5m));
        Assert.Equal("150.00", PriceParser.Format(150m));
    }

    [Theory]
    [InlineData("1.50")]
    [InlineData("1,50")]
    [InlineData("12")]
    public void FormatThenParse_GivesTheSameValue(string text)
    {
        var value = PriceParser.Parse(text).Value;

        Assert.Equal(value, PriceParser.Parse(PriceParser.Format(value)).Value);
    }
}
