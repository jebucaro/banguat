using System.ComponentModel;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using ModelContextProtocol.Server;

namespace Banguat.ExchangeRates.McpServer.Tools;

[McpServerToolType]
public sealed class GetRateTool(GetRate getRate)
{
    [McpServerTool(Name = "get_rate")]
    [Description("Gets today's buy/sell exchange rate for a currency. Defaults to USD if currency is omitted.")]
    public async Task<GetRate.Response> GetRateAsync(
        [Description(CurrencyArgument.Description)]
        string currency = "usd",
        CancellationToken cancellationToken = default)
    {
        Result<GetRate.Response> result = await getRate.ExecuteAsync(currency, cancellationToken);

        if (result.IsFailure)
        {
            throw CurrencyArgument.ToException(result.Error);
        }

        return result.Value;
    }
}