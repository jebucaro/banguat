using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Dates;

namespace Banguat.ExchangeRates.Tests.Common.Dates;

public class IsoDateTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseOptional_NullOrWhitespace_ReturnsNull(string? value)
    {
        Result<DateOnly?> result = IsoDate.ParseOptional("since", value);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public void ParseOptional_ValidDate_ReturnsDate()
    {
        Result<DateOnly?> result = IsoDate.ParseOptional("since", "2026-01-05");

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 1, 5), result.Value);
    }

    [Theory]
    [InlineData("05/01/2026")]
    [InlineData("2026-1-5")]
    [InlineData("nope")]
    public void ParseOptional_WrongFormat_ReturnsInvalidDate(string value)
    {
        Result<DateOnly?> result = IsoDate.ParseOptional("from", value);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.InvalidDate", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(
            $"Invalid value for 'from': '{value}' is not a valid date. Expected format yyyy-MM-dd.",
            result.Error.Description);
    }
}