using System.ComponentModel;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using ModelContextProtocol.Server;

namespace Banguat.ExchangeRates.McpServer.Tools;

[McpServerToolType]
public sealed class GetRateHistoryTool(IBanguatExchangeRateClient client)
{
    [McpServerTool(Name = "get_rate_history")]
    [Description("Gets a currency's rate history, either from a date to today (since) or over a bounded " +
                 "range (from/to). Dates run from 1989-11-06 to today, and one call covers at most 366 days; " +
                 "split longer periods into several calls. Defaults to USD if currency is omitted.")]
    public async Task<LookupRateHistory.Response> GetRateHistoryAsync(
        [Description(CurrencyArgument.Description)]
        string currency = "usd",
        [Description("Start date (yyyy-MM-dd), open-ended to today. Mutually exclusive with from/to.")]
        string? since = null,
        [Description("Start date (yyyy-MM-dd) of a bounded range. Requires to.")]
        string? from = null,
        [Description("End date (yyyy-MM-dd) of a bounded range. Requires from.")]
        string? to = null,
        CancellationToken cancellationToken = default)
    {
        Result<LookupRateHistory.Response> result =
            await client.LookupRateHistoryAsync(currency, since, from, to, cancellationToken);

        if (result.IsFailure)
        {
            throw CurrencyArgument.ToException(result.Error);
        }

        return result.Value;
    }
}