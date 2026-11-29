using System.ComponentModel;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Banguat.ExchangeRates.McpServer.Tools;

[McpServerToolType]
public sealed class GetCurrenciesTool(IBanguatExchangeRateClient client)
{
    [McpServerTool(Name = "get_currencies")]
    [Description(
        "Lists the currencies available from the Banguat exchange rate service, with their numeric codes and display alias.")]
    public async Task<ListCurrencies.Response> GetCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        Result<ListCurrencies.Response> result = await client.ListCurrenciesAsync(cancellationToken);

        if (result.IsFailure)
        {
            throw new McpException(result.Error.Description);
        }

        return result.Value;
    }
}