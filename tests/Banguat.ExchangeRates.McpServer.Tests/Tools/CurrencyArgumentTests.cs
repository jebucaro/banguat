using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.McpServer.Tools;
using ModelContextProtocol;

namespace Banguat.ExchangeRates.McpServer.Tests.Tools;

public class CurrencyArgumentTests
{
    [Fact]
    public void ToException_UnknownCurrency_PointsAtGetCurrencies()
    {
        McpException exception = CurrencyArgument.ToException(BanguatErrors.UnknownCurrency("not-a-currency", null));

        Assert.Contains("not-a-currency", exception.Message);
        Assert.Contains("get_currencies", exception.Message);
    }

    [Fact]
    public void ToException_IsoNumericCode_KeepsTheBanguatCodesExplanation()
    {
        McpException exception = CurrencyArgument.ToException(BanguatErrors.UnknownCurrencyCode(840));

        Assert.Contains("ISO 4217", exception.Message);
        Assert.Contains("get_currencies", exception.Message);
    }

    [Fact]
    public void ToException_OtherErrors_PassTheDescriptionThroughWithoutTheHint()
    {
        McpException exception = CurrencyArgument.ToException(BanguatErrors.Timeout());

        Assert.Equal(BanguatErrors.Timeout().Description, exception.Message);
    }

    [Fact]
    public void Description_WarnsThatCodesAreNotIso4217()
    {
        Assert.Contains("NOT the ISO 4217", CurrencyArgument.Description);
    }
}