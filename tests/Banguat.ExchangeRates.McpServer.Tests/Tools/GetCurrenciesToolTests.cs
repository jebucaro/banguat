using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.McpServer.Tools;
using ModelContextProtocol;
using NSubstitute;

namespace Banguat.ExchangeRates.McpServer.Tests.Tools;

public class GetCurrenciesToolTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task GetCurrenciesAsync_ReturnsTheListingAsIs()
    {
        ListCurrencies.Response response = new(
            2,
            [
                new ListCurrencies.CurrencyEntry(1, "Quetzales", "GTQ"),
                new ListCurrencies.CurrencyEntry(2, "Dólares", "USD")
            ]);
        _client.ListCurrenciesAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(response));
        GetCurrenciesTool tool = new(_client);

        ListCurrencies.Response result = await tool.GetCurrenciesAsync(CancellationToken.None);

        Assert.Equal(response, result);
    }

    [Fact]
    public async Task GetCurrenciesAsync_TransportFailure_ThrowsMcpException()
    {
        _client.ListCurrenciesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ListCurrencies.Response>(Error.Failure("transport", "boom")));
        GetCurrenciesTool tool = new(_client);

        McpException exception =
            await Assert.ThrowsAsync<McpException>(() => tool.GetCurrenciesAsync(CancellationToken.None));

        Assert.Equal("boom", exception.Message);
    }
}