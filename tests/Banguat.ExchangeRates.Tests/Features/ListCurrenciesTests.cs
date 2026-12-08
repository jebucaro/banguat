using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests.Features;

public class ListCurrenciesTests
{
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    private const string Prefix =
        """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesDisponiblesResponse xmlns="http://www.banguat.gob.gt/variables/ws/">""";

    private const string Suffix = "</VariablesDisponiblesResponse></soap:Body></soap:Envelope>";

    private static string Variable(int code, string description)
    {
        return $"<Variable><moneda>{code}</moneda><descripcion>{description}</descripcion></Variable>";
    }

    private static ListCurrencies CreateSlice(Result<XDocument> reply)
    {
        return new ListCurrencies(
            new CurrencyCatalog(new FakeBanguatSoapClient(reply), Calendar),
            new BundledCurrencyAliasCatalog());
    }

    private static Result<XDocument> Reply(params string[] variables)
    {
        string body =
            $"<VariablesDisponiblesResult><Variables>{string.Concat(variables)}</Variables><TotalItems>{variables.Length}</TotalItems></VariablesDisponiblesResult>";
        return Result.Success(XDocument.Parse(Prefix + body + Suffix));
    }

    [Fact]
    public async Task ExecuteAsync_Should_OrderByCode_AndAttachAliases()
    {
        ListCurrencies slice = CreateSlice(Reply(Variable(18, "Euros"), Variable(2, "Dólares"), Variable(999, "Unlisted")));

        Result<ListCurrencies.Response> result = await slice.ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal([2, 18, 999], result.Value.Currencies.Select(c => c.Code));
        Assert.Equal("Dólares", result.Value.Currencies[0].Description);
        Assert.NotNull(result.Value.Currencies[0].Alias);
        Assert.NotNull(result.Value.Currencies[1].Alias);
        Assert.Null(result.Value.Currencies[2].Alias);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnCount()
    {
        ListCurrencies slice = CreateSlice(Reply(Variable(2, "Dólares"), Variable(24, "Euros")));

        Result<ListCurrencies.Response> result = await slice.ExecuteAsync();

        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassThroughCatalogFailure()
    {
        Error error = BanguatErrors.Unavailable();
        ListCurrencies slice = CreateSlice(Result.Failure<XDocument>(error));

        Result<ListCurrencies.Response> result = await slice.ExecuteAsync();

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }
}
