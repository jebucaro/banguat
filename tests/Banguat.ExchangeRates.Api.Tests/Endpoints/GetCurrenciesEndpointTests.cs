using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Api.Endpoints;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;

namespace Banguat.ExchangeRates.Api.Tests.Endpoints;

public class GetCurrenciesEndpointTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task HandleAsync_ReturnsTheListingAsIs()
    {
        ListCurrencies.Response response = new(
            2,
            [
                new ListCurrencies.CurrencyEntry(1, "Quetzales", "GTQ"),
                new ListCurrencies.CurrencyEntry(2, "Dólares", "USD")
            ]);
        _client.ListCurrenciesAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(response));

        Results<Ok<ListCurrencies.Response>, ProblemHttpResult> result =
            await GetCurrenciesEndpoint.HandleAsync(_client, CancellationToken.None);

        Ok<ListCurrencies.Response> ok = Assert.IsType<Ok<ListCurrencies.Response>>(result.Result);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task HandleAsync_TransportFailure_ReturnsProblem()
    {
        _client.ListCurrenciesAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ListCurrencies.Response>(Error.Failure("Banguat.TransportFailure", "boom")));

        Results<Ok<ListCurrencies.Response>, ProblemHttpResult> result =
            await GetCurrenciesEndpoint.HandleAsync(_client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("boom", problem.ProblemDetails.Detail);
    }
}