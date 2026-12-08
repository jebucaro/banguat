using System.Diagnostics;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Tests.Diagnostics;

namespace Banguat.ExchangeRates.Tests.Features;

[Collection(ActivityListenerCollection.Name)]
public class GetRateTests
{
    // 2026-09-23T01:00Z is 19:00 on the 22nd in Guatemala, so the UTC and local dates disagree on purpose.
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    private const string Prefix =
        """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesResponse xmlns="http://www.banguat.gob.gt/variables/ws/">""";

    private const string Suffix = "</VariablesResponse></soap:Body></soap:Envelope>";

    private static Result<XDocument> Reply(string resultBody)
    {
        return Result.Success(XDocument.Parse($"{Prefix}<VariablesResult>{resultBody}</VariablesResult>{Suffix}"));
    }

    private static Result<XDocument> CambioDia(string venta = "17.0271", string totalItems = "1")
    {
        return Reply(
            $"<CambioDia><Var><moneda>18</moneda><fecha>17/08/2026</fecha><venta>{venta}</venta><compra>17.0241</compra></Var></CambioDia><TotalItems>{totalItems}</TotalItems>");
    }

    private static GetRate CreateSlice(FakeBanguatSoapClient soap)
    {
        BundledCurrencyAliasCatalog aliases = new();
        CurrencyResolver resolver = new(new CurrencyCatalog(soap, Calendar), aliases);
        return new GetRate(resolver, aliases, soap, Calendar);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnBuySell_ForCambioDiaShape()
    {
        FakeBanguatSoapClient soap = new(CambioDia());

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("18");

        Assert.True(result.IsSuccess);
        Assert.Equal(new GetRate.Response(18, result.Value.CurrencyAlias, new DateOnly(2026, 8, 17), 17.0241m, 17.0271m),
            result.Value);
        Assert.Equal("Variables", soap.LastOperationName);
        Assert.Equal("18", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "variable")!.Value);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnEqualBuySell_ForCambioDolarShape()
    {
        FakeBanguatSoapClient soap = new(Reply(
            "<CambioDolar><VarDolar><fecha>17/08/2026</fecha><referencia>7.61992</referencia></VarDolar></CambioDolar><TotalItems>1</TotalItems>"));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("usd");

        Assert.True(result.IsSuccess);
        Assert.Equal(new GetRate.Response(2, "USD", new DateOnly(2026, 8, 17), 7.61992m, 7.61992m), result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnNullRate_WhenNeitherShapeIsPopulated()
    {
        FakeBanguatSoapClient soap = new(Reply("<CambioDia /><TotalItems>0</TotalItems>"));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("24");

        Assert.True(result.IsSuccess);
        Assert.Equal(new GetRate.Response(24, "EUR", null, null, null), result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenResultElementIsMissing()
    {
        FakeBanguatSoapClient soap = new(Result.Success(XDocument.Parse($"{Prefix}{Suffix}")));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("18");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenTotalItemsExceedsRows()
    {
        FakeBanguatSoapClient soap = new(CambioDia(totalItems: "6"));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("18");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenVarCannotBeParsed()
    {
        FakeBanguatSoapClient soap = new(CambioDia(venta: ""));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("18");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassCacheForUntilNextGuatemalaDay()
    {
        FakeBanguatSoapClient soap = new(CambioDia());

        await CreateSlice(soap).ExecuteAsync("18");

        Assert.Equal(Calendar.TimeUntilNextDay, soap.LastCacheFor);
        Assert.Equal(TimeSpan.FromHours(5), soap.LastCacheFor);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotCallSoap_WhenCurrencyIsUnknown()
    {
        FakeBanguatSoapClient soap = new(CambioDia());

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("nope");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.Equal(0, soap.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassThroughSoapFailure()
    {
        Error error = BanguatErrors.Timeout();
        FakeBanguatSoapClient soap = new(Result.Failure<XDocument>(error));

        Result<GetRate.Response> result = await CreateSlice(soap).ExecuteAsync("usd");

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_Should_TagActivityWithCurrency()
    {
        FakeBanguatSoapClient soap = new(Reply("<CambioDia /><TotalItems>0</TotalItems>"));

        using ActivitySource activitySource = new(BanguatExchangeRatesDiagnostics.ActivitySourceName);
        using ActivityListener listener = new()
        {
            ShouldListenTo = source => source.Name == BanguatExchangeRatesDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);

        using Activity? activity = activitySource.StartActivity("Probe");
        await CreateSlice(soap).ExecuteAsync("18");

        Assert.Equal(18, activity!.GetTagItem("banguat.currency"));
    }
}
