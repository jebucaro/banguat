---
name: banguat-exchange-rates-mcp
description: Use this skill whenever a task needs a Guatemalan Quetzal (GTQ) exchange rate - today's buy/sell rate, historical rates over a date range, or the currencies Banguat (Guatemala's central bank) publishes. Trigger on any mention of Banguat, Quetzal, GTQ, Guatemala's central bank, or a currency lookup involving Guatemala, even if the user doesn't say "exchange rate". It covers the get_currencies, get_rate and get_rate_history tools of the banguat MCP server.
---

# Banguat exchange rates over MCP

The tool descriptions cover the parameters, the 366-day limit and the code-vs-ISO warning. This is what they leave out.

- **Aliases need no lookup.** Pass `usd`, `eur` or any alias you know straight to the tool. Call `get_currencies` only
  for a currency you can't name an alias for, and never guess a numeric code.
- **An empty `get_rate`** (no date, buy or sell) means Banguat hasn't published a rate for that currency today, for
  example on a weekend or holiday. The currency is fine. Say so, or call `get_rate_history` for the last few days and
  report the latest rate with its date.
- **A timeout from Banguat is temporary.** Retry shortly with the same currency.

## Units

Responses carry no unit, and `buy`/`sell` are not always quetzales.

| Currency (code)             | `buy`/`sell` mean | Quetzales per 1 unit |
|-----------------------------|-------------------|----------------------|
| USD (2)                     | GTQ per 1 USD     | the value itself     |
| EUR (24), GBP (9), XDR (26) | USD per 1 unit    | value x USD rate     |
| Other quoted currencies     | units per 1 USD   | USD rate / value     |

- Always say the unit. For a GTQ figure on a non-USD currency, get the USD rate for the same date (each row's date
  in a history) and say the result is calculated.
- Multiplying: use the USD `buy` for `buy` and the USD `sell` for `sell`. Dividing swaps sides: GTQ buy is USD
  buy / currency `sell`, GTQ sell is USD sell / currency `buy`.
- Discontinued currencies return old rows, so report the date.
- DEM, FRF, ITL, GTQ (1) and codes 22, 28 and 37 are unverified. Don't state a unit or convert them.
- Except for USD, these directions were inferred from the size of published rates, Banguat's service doesn't say.
