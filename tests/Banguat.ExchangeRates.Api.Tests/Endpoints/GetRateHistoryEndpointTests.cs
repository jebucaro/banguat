using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Api.Endpoints;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;

namespace Banguat.ExchangeRates.Api.Tests.Endpoints;

public class GetRateHistoryEndpointTests
{
    private readonly GetRateHistory _getRateHistory = Substitute.For<GetRateHistory>();

    [Fact]
    public async Task HandleAsync_ForwardsTheRawQueryStringsAndReturnsTheHistoryAsIs()
    {
        GetRateHistory.Response response = new(
            24, "EUR", 1, [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 1), 1.1523m, 1.1523m)]);
        _getRateHistory.ExecuteAsync("24", null, "2026-08-01", "2026-08-02", Arg.Any<CancellationToken>())
            .Returns(Result.Success(response));

        Results<Ok<GetRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync(
                "24", null, "2026-08-01", "2026-08-02", _getRateHistory, CancellationToken.None);

        Ok<GetRateHistory.Response> ok = Assert.IsType<Ok<GetRateHistory.Response>>(result.Result);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task HandleAsync_UnknownCurrency_ReturnsNotFoundProblem()
    {
        _getRateHistory.ExecuteAsync("nope", "2026-08-01", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRateHistory.Response>(BanguatErrors.UnknownCurrency("nope", null)));

        Results<Ok<GetRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("nope", "2026-08-01", null, null, _getRateHistory, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
    }

    // Validity rules live in the library (see GetRateHistoryTests). The endpoint turns the library's error into
    // a 400.
    [Fact]
    public async Task HandleAsync_InvalidHistoryRange_ReturnsBadRequestProblem()
    {
        _getRateHistory.ExecuteAsync("usd", null, null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRateHistory.Response>(BanguatErrors.InvalidHistoryRange()));

        Results<Ok<GetRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", null, null, null, _getRateHistory, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("Banguat.InvalidHistoryRange", problem.ProblemDetails.Title);
    }

    [Fact]
    public async Task HandleAsync_InvalidDate_ReturnsBadRequestProblem()
    {
        _getRateHistory.ExecuteAsync("usd", "08/01/2026", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRateHistory.Response>(BanguatErrors.InvalidDate("since", "08/01/2026")));

        Results<Ok<GetRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", "08/01/2026", null, null, _getRateHistory, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("Banguat.InvalidDate", problem.ProblemDetails.Title);
    }

    [Fact]
    public async Task HandleAsync_TransportFailure_ReturnsProblem()
    {
        _getRateHistory.ExecuteAsync("usd", "2026-08-01", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GetRateHistory.Response>(Error.Failure("Banguat.TransportFailure", "boom")));

        Results<Ok<GetRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", "2026-08-01", null, null, _getRateHistory, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("boom", problem.ProblemDetails.Detail);
    }
}