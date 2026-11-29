using Banguat.ExchangeRates.Common;
using ModelContextProtocol;

namespace Banguat.ExchangeRates.McpServer.Tools;

public static class CurrencyArgument
{
    public const string Description =
        "Currency alias (e.g. \"usd\", \"eur\") or Banguat's own numeric code - NOT the ISO 4217 number " +
        "(USD is 2, not 840). See get_currencies. Defaults to \"usd\".";

    public static McpException ToException(Error error)
    {
        return new McpException(error.Type == ErrorType.NotFound
            ? $"{error.Description} Call get_currencies to see valid codes and aliases."
            : error.Description);
    }
}