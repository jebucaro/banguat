using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Tests.Features;

namespace Banguat.ExchangeRates.Tests.Currencies;

public class CurrencyCatalogTests
{
    // 2026-09-23T01:00Z is 19:00 on the 22nd in Guatemala, so the UTC and local dates disagree on purpose.
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    private const string Prefix =
        """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesDisponiblesResponse xmlns="http://www.banguat.gob.gt/variables/ws/">""";

    private const string Suffix = "</VariablesDisponiblesResponse></soap:Body></soap:Envelope>";

    private static FakeBanguatSoapClient Reply(string body)
    {
        return new FakeBanguatSoapClient(Result.Success(XDocument.Parse(Prefix + body + Suffix)));
    }

    [Fact]
    public async Task GetAllAsync_Should_ReturnEntriesInReplyOrder()
    {
        FakeBanguatSoapClient soap = Reply(
            "<VariablesDisponiblesResult><Variables><Variable><moneda>2</moneda><descripcion>Dólares de EE.UU.</descripcion></Variable><Variable><moneda>1</moneda><descripcion>Quetzales</descripcion></Variable></Variables><TotalItems>2</TotalItems></VariablesDisponiblesResult>");
        CurrencyCatalog catalog = new(soap, Calendar);

        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(new CurrencyCode(2), result.Value[0].Code);
        Assert.Equal("Dólares de EE.UU.", result.Value[0].Description);
        Assert.Equal(new CurrencyCode(1), result.Value[1].Code);
        Assert.Equal("Quetzales", result.Value[1].Description);
    }

    [Fact]
    public async Task GetAllAsync_Should_CallVariablesDisponibles_CachedUntilNextGuatemalaDay()
    {
        FakeBanguatSoapClient soap = Reply(
            "<VariablesDisponiblesResult><Variables></Variables><TotalItems>0</TotalItems></VariablesDisponiblesResult>");
        CurrencyCatalog catalog = new(soap, Calendar);

        await catalog.GetAllAsync();

        Assert.Equal("VariablesDisponibles", soap.LastOperationName);
        Assert.Equal(Calendar.TimeUntilNextDay, soap.LastCacheFor);
        Assert.Equal(TimeSpan.FromHours(5), soap.LastCacheFor);
    }

    [Fact]
    public async Task GetAllAsync_Should_PassCancellationTokenToSoapClient()
    {
        FakeBanguatSoapClient soap = Reply(
            "<VariablesDisponiblesResult><Variables></Variables><TotalItems>0</TotalItems></VariablesDisponiblesResult>");
        using CancellationTokenSource cts = new();

        await new CurrencyCatalog(soap, Calendar).GetAllAsync(cts.Token);

        Assert.Equal(cts.Token, soap.LastCancellationToken);
    }

    [Fact]
    public async Task GetAllAsync_Should_ReturnUnexpectedShape_WhenResultMissing()
    {
        CurrencyCatalog catalog = new(Reply(""), Calendar);

        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync();

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task GetAllAsync_Should_ReturnUnexpectedShape_WhenARowHasEmptyMoneda()
    {
        FakeBanguatSoapClient soap = Reply(
            "<VariablesDisponiblesResult><Variables><Variable><moneda></moneda><descripcion>Quetzales</descripcion></Variable><Variable><moneda>2</moneda><descripcion>x</descripcion></Variable></Variables><TotalItems>2</TotalItems></VariablesDisponiblesResult>");
        CurrencyCatalog catalog = new(soap, Calendar);

        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync();

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task GetAllAsync_Should_ReturnUnexpectedShape_WhenTotalItemsExceedsRows()
    {
        FakeBanguatSoapClient soap = Reply(
            "<VariablesDisponiblesResult><Variables><Variable><moneda>1</moneda><descripcion>Quetzales</descripcion></Variable></Variables><TotalItems>7</TotalItems></VariablesDisponiblesResult>");
        CurrencyCatalog catalog = new(soap, Calendar);

        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync();

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task GetAllAsync_Should_PropagateTransportFailure()
    {
        FakeBanguatSoapClient soap = new(Result.Failure<XDocument>(BanguatErrors.TransportFailure()));
        CurrencyCatalog catalog = new(soap, Calendar);

        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync();

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.TransportFailure", result.Error.Code);
    }
}
