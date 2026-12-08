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
    private readonly GetRate _getRate = Substitute.For<GetRate>();

    [Fact]
    public async Task HandleAsync_ReturnsTheLookupAsIs()
    {
        GetRate.Response response = new(2, "USD", new DateOnly(2026, 8, 18), 7.62157m, 7.62157m);
        _getRate.ExecuteAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(response));

        Results<Ok<GetRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("usd", _getRate, CancellationToken.None);

        Ok<GetRate.Response> ok = Assert.IsType<Ok<GetRate.Response>>(result.Result);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task HandleAsync_UnknownCurrency_ReturnsNotFoundProblem()
    {
        _getRate.ExecuteAsync("not-a-currency", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRate.Response>(BanguatErrors.UnknownCurrency("not-a-currency", null)));

        Results<Ok<GetRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("not-a-currency", _getRate, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Contains("not-a-currency", problem.ProblemDetails.Detail);
    }

    [Fact]
    public async Task HandleAsync_TransportFailure_ReturnsProblem()
    {
        _getRate.ExecuteAsync("usd", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRate.Response>(Error.Failure("Banguat.TransportFailure", "boom")));

        Results<Ok<GetRate.Response>, ProblemHttpResult> result =
            await GetRateEndpoint.HandleAsync("usd", _getRate, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("boom", problem.ProblemDetails.Detail);
    }
}