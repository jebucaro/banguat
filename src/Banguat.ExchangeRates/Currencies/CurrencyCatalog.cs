using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Soap.Models;

namespace Banguat.ExchangeRates;

/// <summary>A currency as Banguat lists it.</summary>
public sealed record CurrencyCatalogEntry(CurrencyCode Code, string Description);

/// <summary>The currencies Banguat publishes, cached until the next Guatemala day.</summary>
public sealed class CurrencyCatalog(IBanguatSoapClient soap, IRateCalendar calendar)
{
    private const string OperationName = "VariablesDisponibles";

    /// <summary>Gets every currency Banguat publishes.</summary>
    public async Task<Result<IReadOnlyList<CurrencyCatalogEntry>>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        XElement request = new(BanguatSoapNamespaces.Service + OperationName);

        // Rarely changes, but sharing the daily boundary keeps one expiry rule and guarantees a refresh at least
        // once per Guatemala day.
        return await soap.InvokeAsync(
            OperationName, request, calendar.TimeUntilNextDay, doc => Parse(doc), cancellationToken);
    }

    private static Result<IReadOnlyList<CurrencyCatalogEntry>> Parse(XDocument document)
    {
        XElement? resultElement = document
            .Descendants(BanguatSoapNamespaces.Service + "VariablesDisponiblesResult")
            .FirstOrDefault();

        if (resultElement is null)
        {
            return Result.Failure<IReadOnlyList<CurrencyCatalogEntry>>(BanguatErrors.UnexpectedResponseShape());
        }

        XElement? variablesContainer = resultElement.Element(BanguatSoapNamespaces.Service + "Variables");

        IReadOnlyList<SoapVariable>? variables = SoapXmlParsing.ParseList(
            variablesContainer, BanguatSoapNamespaces.Service + "Variable", SoapVariable.FromElement);

        if (variables is null || !SoapXmlParsing.CheckTotalItems(resultElement, variables.Count))
        {
            return Result.Failure<IReadOnlyList<CurrencyCatalogEntry>>(BanguatErrors.UnexpectedResponseShape());
        }

        IReadOnlyList<CurrencyCatalogEntry> entries = variables
            .Select(variable => new CurrencyCatalogEntry(new CurrencyCode(variable.Moneda), variable.Descripcion))
            .ToList();

        return Result.Success(entries);
    }
}