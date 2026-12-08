using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Api.Common;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Banguat.ExchangeRates.Api.Endpoints;

public sealed class GetRateHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/rates/{currency}/history", HandleAsync)
            .WithTags("Rates")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    }

    internal static async Task<Results<Ok<GetRateHistory.Response>, ProblemHttpResult>> HandleAsync(
        string currency,
        [FromQuery] string? since,
        [FromQuery] string? from,
        [FromQuery] string? to,
        GetRateHistory getRateHistory,
        CancellationToken cancellationToken)
    {
        Result<GetRateHistory.Response> result =
            await getRateHistory.ExecuteAsync(currency, since, from, to, cancellationToken);

        return result.IsFailure ? result.Error.ToProblem() : TypedResults.Ok(result.Value);
    }
}