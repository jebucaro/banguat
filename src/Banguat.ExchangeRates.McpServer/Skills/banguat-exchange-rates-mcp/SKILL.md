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
