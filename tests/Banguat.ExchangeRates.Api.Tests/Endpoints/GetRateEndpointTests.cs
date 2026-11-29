using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Api.Endpoints;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;

namespace Banguat.ExchangeRates.Api.Tests.Endpoints;

public class GetRateEndpointTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task HandleAsync_ReturnsTheLookupAsIs()
    {
        LookupRate.Response response = new(2, "USD", new DateOnly(2026, 8, 18), 7.62157m, 7.62157m);
        _client.LookupRateAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(response));

        Results<Ok<LookupRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("usd", _client, CancellationToken.None);

        Ok<LookupRate.Response> ok = Assert.IsType<Ok<LookupRate.Response>>(result.Result);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task HandleAsync_UnknownCurrency_ReturnsNotFoundProblem()
    {
        _client.LookupRateAsync("not-a-currency", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRate.Response>(BanguatErrors.UnknownCurrency("not-a-currency", null)));

        Results<Ok<LookupRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("not-a-currency", _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Contains("not-a-currency", problem.ProblemDetails.Detail);
    }

    [Fact]
    public async Task HandleAsync_TransportFailure_ReturnsProblem()
    {
        _client.LookupRateAsync("usd", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRate.Response>(Error.Failure("Banguat.TransportFailure", "boom")));

        Results<Ok<LookupRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("usd", _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("boom", problem.ProblemDetails.Detail);
    }
}