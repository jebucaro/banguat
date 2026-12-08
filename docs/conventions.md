# Code conventions

The library has one plain class per use case (a "slice"), one SOAP client and no mediator, decorators or
reflection. These are the rules that keep it that way.

## 1. Slice shape

A slice lives in `Features/<Name>/<Name>.cs`, in namespace `Banguat.ExchangeRates.Features` (the folder is not part
of the namespace). It has a nested `Response` and one `ExecuteAsync` that returns `Result<Response>`. A slice gets
its data in one of two ways:

- It calls SOAP directly: it names its operation with a constant and nests a private `Parser`, builds the request
  and passes the parser to the SOAP client. A slice may use more than one operation (`GetRateHistory` has
  `SinceOperationName` and `RangeOperationName`).
- It goes through a shared service in `Currencies/` that owns the operation (`ListCurrencies` calls
  `CurrencyCatalog`, which owns `VariablesDisponibles`).

```csharp
public class GetRate(CurrencyResolver resolver, ICurrencyAliasCatalog aliases,
    IBanguatSoapClient soap, IRateCalendar calendar)
{
    private const string OperationName = "Variables";

    public sealed record Response(int Currency, string? CurrencyAlias, DateOnly? Date, decimal? Buy, decimal? Sell);

    public virtual async Task<Result<Response>> ExecuteAsync(string currency, CancellationToken cancellationToken = default)
    {
        // ...resolve the currency, then:
        string? alias = aliases.GetAlias(code);
        return await soap.InvokeAsync(
            OperationName, request, calendar.TimeUntilNextDay,
            doc => Parser.Parse(doc, code.Value, alias), cancellationToken);
    }

    private static class Parser { /* XDocument -> Result<Response> */ }
}
```

Failures are values (`Result`, `BanguatErrors`), not exceptions.

## 2. Slices never call each other

If two slices need the same logic, move it out: currency lookup is in `Currencies/` (`CurrencyCatalog`,
`CurrencyResolver`), SOAP plumbing in `Soap/`, dates and errors in `Common/`. Types in `Currencies/` stay in
namespace `Banguat.ExchangeRates`; there is no `Currencies` namespace.

## 3. Only `BanguatSoapClient` does HTTP, caching and tracing

Callers talk to `IBanguatSoapClient`, the one interface kept, and it is the test seam. It has one method:

```csharp
Task<Result<T>> InvokeAsync<T>(string operationName, XElement operation, TimeSpan cacheFor,
    Func<XDocument, Result<T>> parse, CancellationToken cancellationToken = default);
```

Whoever calls `InvokeAsync` (a slice, or a shared service such as `CurrencyCatalog`) passes its own parser and decides
the cache duration, always as an explicit `cacheFor` argument; there is no default. A zero `cacheFor` means do not
cache. Slices may tag the current `Activity` (for example `banguat.currency`), but the spans and metrics are created
only by `BanguatSoapClient`.

A reply is cached only after the caller's parser accepts it. The cache stores the raw SOAP XML, and a cached entry
is parsed again on every hit: one the parser rejects (or that is not valid XML) counts as a miss and is replaced by
a fresh reply. A fresh reply the parser rejects is not cached; it is logged, traced and counted as a failed call like
a transport failure, and the parser's error is returned.

Operators can override it in configuration, keyed by SOAP operation name (`Variables`, `VariablesDisponibles`,
`TipoCambioFechaInicialMoneda`, `TipoCambioRangoMoneda`):

```json
{ "Caching": { "DurationOverrides": { "TipoCambioRangoMoneda": "00:10:00", "Variables": "00:00:00" } } }
```

A zero override turns caching off for that operation. Negative override values are rejected at startup by the
options validation in `DependencyInjection.cs`.

## 4. Registration is explicit

`AddBanguatExchangeRates` has one line per class (`services.AddScoped<GetRate>();`). The library does not scan
assemblies. A new slice that is not registered fails at first resolve.

## 5. Why `ExecuteAsync` is `virtual`

Hosts inject the slice class directly. So host tests can replace it, `ExecuteAsync` is `public virtual` and the class
has a `protected` parameterless constructor (`protected GetRate() : this(null!, null!, null!, null!) { }`):

```csharp
private readonly GetRate _getRate = Substitute.For<GetRate>();
_getRate.ExecuteAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(response));
```

Never call a slice method other than `ExecuteAsync` from a host.

## 6. Hosts

Hosts (Api, McpServer, Cli) take the slice class in the constructor or handler, call `ExecuteAsync`, and map the
`Result` themselves: `ToProblem()` in the Api, `CurrencyArgument.ToException` in MCP, the error reporter in the
Cli. The library knows nothing about HTTP status codes or exit codes.

```csharp
Result<GetRate.Response> result = await getRate.ExecuteAsync(currency, cancellationToken);
return result.IsFailure ? result.Error.ToProblem() : TypedResults.Ok(result.Value);
```

## 7. Adding a use case

1. `Features/<Name>/<Name>.cs` with `Response`, `ExecuteAsync` (`virtual`) and the protected constructor. If it calls
   SOAP directly, add the operation-name constant and a nested `Parser`, pass the parser to `InvokeAsync`, and pick
   `cacheFor` deliberately. If another slice needs the same data, put the call in a shared service in `Currencies/`
   (namespace `Banguat.ExchangeRates`) and have the slice use that instead, as `ListCurrencies` uses `CurrencyCatalog`.
2. Add `services.AddScoped<Name>();` in `DependencyInjection.cs`.
3. Api: `Endpoints/<Name>Endpoint.cs`, then add `services.AddSingleton<IEndpoint, <Name>Endpoint>();` in
   `AddApiEndpoints`.
4. MCP: `Tools/<Name>Tool.cs` with `[McpServerToolType]`, then add `.WithTools<<Name>Tool>()` in
   `Hosting/McpToolRegistration.cs`. The attribute alone does not expose the tool.
5. Cli: `Commands/<Name>Command.cs`, plus a view if it has rich output, then add
   `services.AddTransient<<Name>Command>();` in `Program.CreateServices`.
6. Slice test in `tests/Banguat.ExchangeRates.Tests/Features/<Name>Tests.cs`, using `FakeBanguatSoapClient`.
7. One test per host, substituting the slice: `Api.Tests/Endpoints`, `McpServer.Tests/Tools`, `Cli.Tests`.
   All three hosts register explicitly (`AddApiEndpoints`, `Program.CreateServices`, `McpToolRegistration`), so each
   needs its own line; the Api and Cli tests fail if one is forgotten.
8. If the shape of a response changes, update the skills in the Cli and MCP projects.
