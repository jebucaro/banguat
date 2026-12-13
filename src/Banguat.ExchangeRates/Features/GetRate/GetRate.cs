using System.Diagnostics;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Soap.Models;

namespace Banguat.ExchangeRates.Features;

/// <summary>Gets today's exchange rate for one currency.</summary>
public class GetRate(
    CurrencyResolver resolver,
    ICurrencyAliasCatalog aliases,
    IBanguatSoapClient soap,
    IRateCalendar calendar)
{
    private const string OperationName = "Variables";

    // Lets host tests substitute this class.
    protected GetRate() : this(null!, null!, null!, null!) { }

    /// <summary>Date, Buy and Sell are null when Banguat has no rate published for today.</summary>
    public sealed record Response(int Currency, string? CurrencyAlias, DateOnly? Date, decimal? Buy, decimal? Sell);

    /// <summary>Gets today's rate.</summary>
    /// <param name="currency">An alias such as <c>usd</c>, or a Banguat numeric code.</param>
    /// <param name="cancellationToken">The caller's cancellation.</param>
    public virtual async Task<Result<Response>> ExecuteAsync(
        string currency, CancellationToken cancellationToken = default)
    {
        Result<CurrencyCode> resolved = await resolver.ResolveAsync(currency, cancellationToken);
        if (resolved.IsFailure)
        {
            return Result.Failure<Response>(resolved.Error);
        }

        CurrencyCode code = resolved.Value;
        Activity.Current?.SetTag("banguat.currency", code.Value);

        XElement request = new(
            BanguatSoapNamespaces.Service + OperationName,
            new XElement(BanguatSoapNamespaces.Service + "variable", code.Value));

        // One published rate per Guatemala business day, so today's value is good until the local day rolls over.
        string? alias = aliases.GetAlias(code);
        return await soap.InvokeAsync(
            OperationName, request, calendar.TimeUntilNextDay,
            doc => Parser.Parse(doc, code.Value, alias), cancellationToken);
    }

    private static class Parser
    {
        internal static Result<Response> Parse(XDocument document, int currency, string? alias)
        {
            XElement? resultElement = document
                .Descendants(BanguatSoapNamespaces.Service + "VariablesResult")
                .FirstOrDefault();

            if (resultElement is null)
            {
                return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
            }

            XElement? cambioDiaContainer = resultElement.Element(BanguatSoapNamespaces.Service + "CambioDia");
            IReadOnlyList<SoapVar>? vars = SoapXmlParsing.ParseList(
                cambioDiaContainer, BanguatSoapNamespaces.Service + "Var", SoapVar.FromElement);

            if (vars is null)
            {
                return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
            }

            if (vars.Count > 0)
            {
                if (!SoapXmlParsing.CheckTotalItems(resultElement, vars.Count))
                {
                    return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
                }

                SoapVar first = vars[0];
                return Result.Success(new Response(currency, alias, first.Fecha, first.Compra, first.Venta));
            }

            XElement? cambioDolarContainer = resultElement.Element(BanguatSoapNamespaces.Service + "CambioDolar");
            IReadOnlyList<SoapVarDolar>? varDolars = SoapXmlParsing.ParseList(
                cambioDolarContainer, BanguatSoapNamespaces.Service + "VarDolar", SoapVarDolar.FromElement);

            // TotalItems counts whichever list Banguat populated, or 0 when neither is.
            if (varDolars is null || !SoapXmlParsing.CheckTotalItems(resultElement, varDolars.Count))
            {
                return Result.Failure<Response>(BanguatErrors.UnexpectedResponseShape());
            }

            // For USD the service returns one reference rate, so Buy and Sell carry the same value.
            return Result.Success(varDolars.Count > 0
                ? new Response(currency, alias, varDolars[0].Fecha, varDolars[0].Referencia, varDolars[0].Referencia)
                : new Response(currency, alias, null, null, null));
        }
    }
}