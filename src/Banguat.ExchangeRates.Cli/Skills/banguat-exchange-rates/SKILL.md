---
name: banguat-exchange-rates
description: Use this skill whenever a task needs a Guatemalan Quetzal (GTQ) exchange rate - today's buy/sell rate, historical rates over a date range, or the list of currencies Banguat (Guatemala's central bank) publishes rates for. Trigger on any mention of Banguat, Quetzal, GTQ, Guatemala's central bank, or a currency conversion/lookup involving Guatemala, even if the user doesn't name this CLI or say "exchange rate" explicitly. Use whenever the `banguat-exchangerates-cli` binary is available and no other tool (MCP server, API docs, internet access to Banguat's SOAP service) is - this skill is the only source of truth for how to drive it.
---

# Banguat Exchange Rates CLI

`banguat-exchangerates-cli` queries Banguat's SOAP exchange-rate service for exchange rates. The unit depends on the currency, see Units.

| Command                                                                     | Purpose                                                            |
|-----------------------------------------------------------------------------|--------------------------------------------------------------------|
| `currencies`                                                                | List every currency Banguat publishes, with numeric code and alias |
| `rate --currency <id\|alias>`                                               | Today's buy/sell rate (defaults to USD, code `2`)                  |
| `rate history --since <yyyy-MM-dd> --currency <id\|alias>`                  | History from a date to today                                       |
| `rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd> --currency <id\|alias>` | History over a bounded range (exclusive with `--since`)            |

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

## Working rules

- **Resolve the currency from `known-currencies.md` (next to this file).** It is generated from the same catalog
  `--currency` uses, so a listed alias works as-is; don't re-check it with `currencies`. Only if the currency isn't
  listed, run `currencies` for its numeric code. Banguat's codes are not ISO 4217, so never guess one.
- **Leave the output format alone.** Captured output defaults to `toon`, a compact text format with the same fields as
  JSON, and you can read values straight from it. Add `-o json` only when you will feed the result to a script, for
  example to aggregate a long history. Never use `rich`: it is a human layout, not a stable format.
- **Failures** print `error:` and `help:` on stdout and exit non-zero: 2 means fix the input, 1 means it couldn't be
  completed. Either way, do what `help` says.
- Read `reference.md` before parsing output: it has the output shapes, the "no data" responses, date limits and error
  formats.

Re-run `skill install --scope local|user|both` after upgrading the CLI to refresh this skill.
