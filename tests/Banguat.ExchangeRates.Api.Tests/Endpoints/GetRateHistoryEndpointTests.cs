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
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task HandleAsync_ForwardsTheRawQueryStringsAndReturnsTheHistoryAsIs()
    {
        LookupRateHistory.Response response = new(
            24, "EUR", 1, [new LookupRateHistory.RatePoint(new DateOnly(2026, 8, 1), 1.1523m, 1.1523m)]);
        _client.LookupRateHistoryAsync("24", null, "2026-08-01", "2026-08-02", Arg.Any<CancellationToken>())
            .Returns(Result.Success(response));

        Results<Ok<LookupRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync(
                "24", null, "2026-08-01", "2026-08-02", _client, CancellationToken.None);

        Ok<LookupRateHistory.Response> ok = Assert.IsType<Ok<LookupRateHistory.Response>>(result.Result);
        Assert.Equal(response, ok.Value);
    }

    [Fact]
    public async Task HandleAsync_UnknownCurrency_ReturnsNotFoundProblem()
    {
        _client.LookupRateHistoryAsync("nope", "2026-08-01", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.UnknownCurrency("nope", null)));

        Results<Ok<LookupRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("nope", "2026-08-01", null, null, _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
    }

    // Validity rules live in the library (see LookupRateHistoryTests). The endpoint turns the library's error into
    // a 400.
    [Fact]
    public async Task HandleAsync_InvalidHistoryRange_ReturnsBadRequestProblem()
    {
        _client.LookupRateHistoryAsync("usd", null, null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.InvalidHistoryRange()));

        Results<Ok<LookupRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", null, null, null, _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("Banguat.InvalidHistoryRange", problem.ProblemDetails.Title);
    }

    [Fact]
    public async Task HandleAsync_InvalidDate_ReturnsBadRequestProblem()
    {
        _client.LookupRateHistoryAsync("usd", "08/01/2026", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.InvalidDate("since", "08/01/2026")));

        Results<Ok<LookupRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", "08/01/2026", null, null, _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("Banguat.InvalidDate", problem.ProblemDetails.Title);
    }

    [Fact]
    public async Task HandleAsync_TransportFailure_ReturnsProblem()
    {
        _client.LookupRateHistoryAsync("usd", "2026-08-01", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(Error.Failure("Banguat.TransportFailure", "boom")));

        Results<Ok<LookupRateHistory.Response>, ProblemHttpResult> result =
            await GetRateHistoryEndpoint.HandleAsync("usd", "2026-08-01", null, null, _client, CancellationToken.None);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
        Assert.Equal("boom", problem.ProblemDetails.Detail);
    }
}