---
name: banguat-exchange-rates
description: Use this skill whenever a task needs a Guatemalan Quetzal (GTQ) exchange rate - today's buy/sell rate, historical rates over a date range, or the list of currencies Banguat (Guatemala's central bank) publishes rates for. Trigger on any mention of Banguat, Quetzal, GTQ, Guatemala's central bank, or a currency conversion/lookup involving Guatemala, even if the user doesn't name this CLI or say "exchange rate" explicitly. Use whenever the `banguat-exchangerates-cli` binary is available and no other tool (MCP server, API docs, internet access to Banguat's SOAP service) is - this skill is the only source of truth for how to drive it.
---

# Banguat Exchange Rates CLI

`banguat-exchangerates-cli` queries Banguat's SOAP exchange-rate service for a currency's buy/sell rate against GTQ.
If the binary isn't on PATH but you're in a checkout of its repo, use
`dotnet run --project src/Banguat.ExchangeRates.Cli -- <command>` instead.

| Command                                                                     | Purpose                                                            |
|-----------------------------------------------------------------------------|--------------------------------------------------------------------|
| `currencies`                                                                | List every currency Banguat publishes, with numeric code and alias |
| `rate --currency <id\|alias>`                                               | Today's buy/sell rate (defaults to USD, code `2`)                  |
| `rate history --since <yyyy-MM-dd> --currency <id\|alias>`                  | History from a date to today                                       |
| `rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd> --currency <id\|alias>` | History over a bounded range (exclusive with `--since`)            |

## Working rules

- **Resolve the currency from `known-currencies.md` (next to this file).** It is generated from the same catalog
  `--currency` uses, so a listed alias works as-is; don't re-check it with `currencies`. Only if the currency isn't
  listed, run `currencies` for its numeric code. Banguat's codes are not ISO 4217, so never guess one.
- **Leave the output format alone.** Captured output defaults to `toon`, a compact text format with the same fields as
  JSON, and you can read values straight from it. Add `-o json` only when you will feed the result to a script, for
  example to aggregate a long history. Never use `rich`: it is a human layout, not a stable format.
- **Failures** print one message and exit non-zero. Check the exit code.
- Read `reference.md` before parsing output: it has the output shapes, the "no data" responses, date limits and error
  formats.

Re-run `skill install --scope local|user|both` after upgrading the CLI to refresh this skill.
