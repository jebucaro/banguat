using System.Diagnostics;
using System.Globalization;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Soap.Models;

namespace Banguat.ExchangeRates.Features;

/// <summary>Gets the exchange rates of one currency over a period.</summary>
public class GetRateHistory(
    CurrencyResolver resolver,
    ICurrencyAliasCatalog aliases,
    IBanguatSoapClient soap,
    IRateCalendar calendar)
{
    private const string SinceOperationName = "TipoCambioFechaInicialMoneda";
    private const string RangeOperationName = "TipoCambioRangoMoneda";

    // Lets host tests substitute this class.
    protected GetRateHistory() : this(null!, null!, null!, null!) { }

    /// <summary>The rate on one day.</summary>
    public sealed record RatePoint(DateOnly Date, decimal Buy, decimal Sell);

    /// <summary>The rates found for the requested period.</summary>
    public sealed record Response(int Currency, string? CurrencyAlias, int Count, IReadOnlyList<RatePoint> History);

    /// <summary>Pass since alone for an open-ended range, or from and to for a bounded one.</summary>
    public virtual async Task<Result<Response>> ExecuteAsync(
        string currency, string? since = null, string? from = null, string? to = null,
        CancellationToken cancellationToken = default)
    {
        // Dates first, resolving can call Banguat and an outage would hide the bad input.
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> dates = HistoryDates.Parse(since, from, to, calendar);
        if (dates.IsFailure)
        {
            return Result.Failure<Response>(dates.Error);
        }

        Result<CurrencyCode> resolved = await resolver.ResolveAsync(currency, cancellationToken);
        if (resolved.IsFailure)
        {
            return Result.Failure<Response>(resolved.Error);
        }

        CurrencyCode code = resolved.Value;
        Activity.Current?.SetTag("banguat.currency", code.Value);

        (DateOnly? parsedSince, DateOnly? parsedFrom, DateOnly? parsedTo) = dates.Value;
        (string operationName, XElement request) = parsedSince is { } start
            ? BuildSinceRequest(start, code)
            : BuildRangeRequest(parsedFrom!.Value, parsedTo!.Value, code);

        // Ranges that ended before today can't gain points. Ones reaching today, and the open-ended "since", get
        // refetched after the Guatemala day rolls over to pick up the new rate.
        TimeSpan cacheFor = parsedTo is { } end ? calendar.LifetimeForRangeEnding(end) : calendar.TimeUntilNextDay;

        string? alias = aliases.GetAlias(code);
        return await soap.InvokeAsync(
            operationName, request, cacheFor,
            doc => Parser.Parse(doc, operationName, code.Value, alias), cancellationToken);
    }

    private static (string, XElement) BuildSinceRequest(DateOnly since, CurrencyCode currency)
    {
        Activity.Current?.SetTag("banguat.date.since", since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return (SinceOperationName, new XElement(
            BanguatSoapNamespaces.Service + SinceOperationName,
            new XElement(
                BanguatSoapNamespaces.Service + "fechainit",
                since.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            new XElement(BanguatSoapNamespaces.Service + "moneda", currency.Value)));
    }

    private static (string, XElement) BuildRangeRequest(DateOnly from, DateOnly to, CurrencyCode currency)
    {
        Activity.Current?.SetTag("banguat.date.from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Activity.Current?.SetTag("banguat.date.to", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        return (RangeOperationName, new XElement(
            BanguatSoapNamespaces.Service + RangeOperationName,
            new XElement(
                BanguatSoapNamespaces.Service + "fechainit",
                from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            new XElement(
                BanguatSoapNamespaces.Service + "fechafin",
                to.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            new XElement(BanguatSoapNamespaces.Service + "moneda", currency.Value)));
    }

    private static class Parser
    {
        // Both operations return the same <Vars>/<Var> payload inside a "{operation}Result" element.
        internal static Result<Response> Parse(XDocument document, string operationName, int currency, string? alias)
        {
            XElement? resultElement = document
                .Descendants(BanguatSoapNamespaces.Service + $"{operationName}Result")
                .FirstOrDefault();

            if (resultElement is null)
            {
                return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
            }

            XElement? varsContainer = resultElement.Element(BanguatSoapNamespaces.Service + "Vars");
            IReadOnlyList<SoapVar>? vars = SoapXmlParsing.ParseList(
                varsContainer, BanguatSoapNamespaces.Service + "Var", SoapVar.FromElement);

            if (vars is null || !SoapXmlParsing.CheckTotalItems(resultElement, vars.Count))
            {
                return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
            }

            List<RatePoint> points = vars.Select(v => new RatePoint(v.Fecha, v.Compra, v.Venta)).ToList();

            return Result.Success(new Response(currency, alias, points.Count, points));
        }
    }
}