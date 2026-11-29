using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.McpServer.Tools;
using ModelContextProtocol;
using NSubstitute;

namespace Banguat.ExchangeRates.McpServer.Tests.Tools;

public class GetRateToolTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task GetRateAsync_ReturnsTheLookupAsIs()
    {
        LookupRate.Response response = new(2, "USD", new DateOnly(2026, 8, 18), 7.62157m, 7.62157m);
        _client.LookupRateAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(response));
        GetRateTool tool = new(_client);

        LookupRate.Response result = await tool.GetRateAsync("usd", CancellationToken.None);

        Assert.Equal(response, result);
    }

    [Fact]
    public async Task GetRateAsync_UnknownCurrency_ThrowsMcpExceptionPointingAtGetCurrencies()
    {
        _client.LookupRateAsync("not-a-currency", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRate.Response>(BanguatErrors.UnknownCurrency("not-a-currency", null)));
        GetRateTool tool = new(_client);

        McpException exception =
            await Assert.ThrowsAsync<McpException>(() => tool.GetRateAsync("not-a-currency", CancellationToken.None));

        Assert.Contains("get_currencies", exception.Message);
    }

    [Fact]
    public async Task GetRateAsync_RateTimesOut_ThrowsMcpExceptionWithGenericMessage()
    {
        _client.LookupRateAsync("usd", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRate.Response>(BanguatErrors.Timeout()));
        GetRateTool tool = new(_client);

        McpException exception =
            await Assert.ThrowsAsync<McpException>(() => tool.GetRateAsync("usd", CancellationToken.None));

        Assert.Equal(BanguatErrors.Timeout().Description, exception.Message);
    }
}