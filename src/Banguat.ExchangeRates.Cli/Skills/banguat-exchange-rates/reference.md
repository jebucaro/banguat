# Command reference

Examples use `banguat-exchangerates-cli`; from a source checkout use
`dotnet run --project src/Banguat.ExchangeRates.Cli --`
(note the `--`) instead. Running it with no arguments prints a short home view.

## Output formats

`--output|-o rich|toon|json`. With no flag, a terminal gets `rich` and anything piped or captured (your shell tool)
gets `toon`. `toon` carries the same fields as `json` in about a third of the size: scalars are `key: value` lines, and
arrays declare their columns once, e.g. `history[3]{date,buy,sell}:` followed by one indented row per item. Reading
values and doing arithmetic by eye from `toon` stayed exact in tests up to 183 rows. Use `json` when a script will
process the data (long histories, aggregates) or you need strict parsing.

## `currencies`

```json
{
  "count": 40,
  "currencies": [
    { "code": 2, "description": "Dólares de EE.UU.", "alias": "USD" },
    { "code": 22, "description": "Bolivares Venezolanos", "alias": null }
  ],
  "help": ["..."]
}
```

`alias` is `null` (blank in `rich`) for about a quarter of currencies. Descriptions are in Spanish. Pass `code` or
`alias` to `--currency`.

## `rate [--currency <id|alias>]`

```
date: 2026-11-27
currency: 2
currencyAlias: USD
buy: 7.65281
sell: 7.65281
help[1]: rate history --since <date> --currency USD
```

If Banguat has published no rate today, the response is only `currency` and `currencyAlias`, with no
`date`/`buy`/`sell`. Check that `date` exists before reading the rates, and report it: the latest published rate can be
from a previous day.

## `rate history`

Use either `--since <date>` or `--from <date> --to <date>`; both or neither is rejected. Dates must be between
1989-11-06 and today (Guatemala time), and one call covers at most 366 days (`--since` counts as ending today). For
longer periods, make one call per year and concatenate the rows.

```
currency: 24
currencyAlias: EUR
count: 3
history[3]{date,buy,sell}:
  2026-11-24,1.0969,1.0969
  2026-11-25,1.0943,1.0944
  2026-11-26,1.0986,1.0986
```

An empty range returns `count: 0` with exit code 0. Check `count`, not just the exit code. Dates with no published
rate (e.g. some weekends) are simply absent.

## `--currency` values

A Banguat numeric code (digits only) or a case-insensitive alias. A code Banguat doesn't publish (e.g. ISO `840`)
fails with "Unknown currency", so an empty `rate` result for an accepted currency means no rate is published today.
A near-miss alias gets a suggestion, e.g.
`Unknown currency 'USB'. Did you mean: USD? Run 'currencies' to see all codes.`

## Errors

One message and a non-zero exit code: `{ "error": "<message>" }` in `json`, `error: "<message>"` in `toon`, a red line
in
`rich`. Argument-parsing errors (unknown option, malformed value) are always plain usage text, and `skill install` has
no `--output`. If Banguat doesn't answer within about 10 seconds you get a service-unavailable error: retry, and don't
change `--currency`.
