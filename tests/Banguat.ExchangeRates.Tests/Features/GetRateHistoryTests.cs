using System.Diagnostics;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Tests.Diagnostics;

namespace Banguat.ExchangeRates.Tests.Features;

[Collection(ActivityListenerCollection.Name)]
public class GetRateHistoryTests
{
    // 2026-09-23T01:00Z is 19:00 on the 22nd in Guatemala, so the UTC and local dates disagree on purpose.
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    private const string SinceOperation = "TipoCambioFechaInicialMoneda";
    private const string RangeOperation = "TipoCambioRangoMoneda";

    private static Result<XDocument> Reply(string operation, string? resultBody)
    {
        string result = resultBody is null ? string.Empty : $"<{operation}Result>{resultBody}</{operation}Result>";
        return Result.Success(XDocument.Parse(
            $"""<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><{operation}Response xmlns="http://www.banguat.gob.gt/variables/ws/">{result}</{operation}Response></soap:Body></soap:Envelope>"""));
    }

    private static Result<XDocument> Rows(
        string operation, string date = "17/08/2026", string buy = "17.0241", string sell = "17.0271",
        string totalItems = "1")
    {
        return Reply(
            operation,
            $"<Vars><Var><moneda>18</moneda><fecha>{date}</fecha><venta>{sell}</venta><compra>{buy}</compra></Var></Vars><TotalItems>{totalItems}</TotalItems>");
    }

    private static GetRateHistory CreateSlice(FakeBanguatSoapClient soap)
    {
        BundledCurrencyAliasCatalog aliases = new();
        CurrencyResolver resolver = new(new CurrencyCatalog(soap, Calendar), aliases);
        return new GetRateHistory(resolver, aliases, soap, Calendar);
    }

    [Fact]
    public async Task ExecuteAsync_Should_UseSinceOperation_AndFormatDate_ddMMyyyy()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        Result<GetRateHistory.Response> result = await CreateSlice(soap).ExecuteAsync("18", since: "2026-08-17");

        Assert.True(result.IsSuccess);
        GetRateHistory.RatePoint point = Assert.Single(result.Value.History);
        Assert.Equal(new GetRateHistory.RatePoint(new DateOnly(2026, 8, 17), 17.0241m, 17.0271m), point);
        Assert.Equal(SinceOperation, soap.LastOperationName);
        Assert.Equal("17/08/2026", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "fechainit")!.Value);
        Assert.Equal("18", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "moneda")!.Value);
    }

    [Fact]
    public async Task ExecuteAsync_Should_UseRangeOperation_ForFromTo()
    {
        FakeBanguatSoapClient soap = new(Rows(RangeOperation, "03/08/2026", "17.2953", "17.2985"));

        Result<GetRateHistory.Response> result =
            await CreateSlice(soap).ExecuteAsync("18", from: "2026-08-01", to: "2026-08-03");

        Assert.True(result.IsSuccess);
        GetRateHistory.RatePoint point = Assert.Single(result.Value.History);
        Assert.Equal(17.2953m, point.Buy);
        Assert.Equal(17.2985m, point.Sell);
        Assert.Equal(RangeOperation, soap.LastOperationName);
        Assert.Equal("18", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "moneda")!.Value);
        Assert.Equal("01/08/2026", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "fechainit")!.Value);
        Assert.Equal("03/08/2026", soap.LastOperation!.Element(BanguatSoapNamespaces.Service + "fechafin")!.Value);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnCountAndPoints_WithTheAliasAttached()
    {
        FakeBanguatSoapClient soap = new(Reply(
            RangeOperation,
            "<Vars><Var><moneda>2</moneda><fecha>05/01/2026</fecha><venta>7.66</venta><compra>7.65</compra></Var>" +
            "<Var><moneda>2</moneda><fecha>06/01/2026</fecha><venta>7.68</venta><compra>7.67</compra></Var></Vars>" +
            "<TotalItems>2</TotalItems>"));

        Result<GetRateHistory.Response> result =
            await CreateSlice(soap).ExecuteAsync("usd", from: "2026-01-05", to: "2026-01-06");

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Currency);
        Assert.Equal("USD", result.Value.CurrencyAlias);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(result.Value.History.Count, result.Value.Count);
        Assert.Equal(new GetRateHistory.RatePoint(new DateOnly(2026, 1, 6), 7.67m, 7.68m), result.Value.History[1]);
    }

    [Fact]
    public async Task ExecuteAsync_Should_TreatWhitespaceDatesAsOmitted()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        Result<GetRateHistory.Response> result =
            await CreateSlice(soap).ExecuteAsync("18", "2026-08-17", " ", "");

        Assert.True(result.IsSuccess);
        Assert.Equal(SinceOperation, soap.LastOperationName);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReportDateError_BeforeAnyCurrencyLookup()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        // "18" is numeric, so resolving it would hit the catalog through the soap client.
        Result<GetRateHistory.Response> result = await CreateSlice(soap).ExecuteAsync("18", "garbage");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.InvalidDate", result.Error.Code);
        Assert.Equal(0, soap.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReportTheDate_WhenBothCurrencyAndDateAreBad()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        Result<GetRateHistory.Response> result = await CreateSlice(soap).ExecuteAsync("nope", "garbage");

        Assert.Equal("Banguat.InvalidDate", result.Error.Code);
        Assert.Equal(0, soap.CallCount);
    }

    [Theory]
    [InlineData(null, null, null, "Banguat.InvalidHistoryRange")]
    [InlineData("2026-01-05", "2026-01-05", null, "Banguat.InvalidHistoryRange")]
    [InlineData("2099-01-01", null, null, "Banguat.DateInFuture")]
    [InlineData(null, "2026-01-06", "2026-01-05", "Banguat.InvalidDateRange")]
    public async Task ExecuteAsync_Should_RejectBadDates_WithoutCallingBanguat(
        string? since, string? from, string? to, string expectedCode)
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        Result<GetRateHistory.Response> result = await CreateSlice(soap).ExecuteAsync("usd", since, from, to);

        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Equal(0, soap.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnUnknownCurrency_WithoutCallingSoap()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        Result<GetRateHistory.Response> result = await CreateSlice(soap).ExecuteAsync("nope", "2026-08-17");

        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.Equal(0, soap.CallCount);
    }

    [Theory]
    [InlineData(SinceOperation)]
    [InlineData(RangeOperation)]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenResultElementIsMissing(string operation)
    {
        FakeBanguatSoapClient soap = new(Reply(operation, null));

        Result<GetRateHistory.Response> result = await ExecuteFor(soap, operation);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Theory]
    [InlineData(SinceOperation)]
    [InlineData(RangeOperation)]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenTotalItemsExceedsRows(string operation)
    {
        FakeBanguatSoapClient soap = new(Rows(operation, totalItems: "6"));

        Result<GetRateHistory.Response> result = await ExecuteFor(soap, operation);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Theory]
    [InlineData(SinceOperation)]
    [InlineData(RangeOperation)]
    public async Task ExecuteAsync_Should_FailWithUnexpectedShape_WhenARowHasEmptyVenta(string operation)
    {
        FakeBanguatSoapClient soap = new(Rows(operation, sell: ""));

        Result<GetRateHistory.Response> result = await ExecuteFor(soap, operation);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnexpectedResponseShape", result.Error.Code);
    }

    [Theory]
    [InlineData(SinceOperation)]
    [InlineData(RangeOperation)]
    public async Task ExecuteAsync_Should_PassThroughSoapFailure(string operation)
    {
        Error error = BanguatErrors.TransportFailure();
        FakeBanguatSoapClient soap = new(Result.Failure<XDocument>(error));

        // An alias needs no catalog call, so the failure comes from the history call.
        Result<GetRateHistory.Response> result = await ExecuteFor(soap, operation, "usd");

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassCacheFor_TimeUntilNextDay_ForSince()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));

        await CreateSlice(soap).ExecuteAsync("18", "2026-08-17");

        Assert.Equal(Calendar.TimeUntilNextDay, soap.LastCacheFor);
        Assert.Equal(TimeSpan.FromHours(5), soap.LastCacheFor);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassCacheFor_LifetimeForRangeEnding_ForBoundedRange()
    {
        FakeBanguatSoapClient soap = new(Rows(RangeOperation));

        await CreateSlice(soap).ExecuteAsync("18", from: "2026-08-01", to: "2026-08-03");

        Assert.Equal(Calendar.LifetimeForRangeEnding(new DateOnly(2026, 8, 3)), soap.LastCacheFor);
        Assert.Equal(CacheDurationDefaults.StableHistory, soap.LastCacheFor);
    }

    // Regression guard: the boundary used DateTime.UtcNow, so in the last six hours of a Guatemala day a range
    // ending today looked like closed history and got cached for 24h.
    [Fact]
    public async Task ExecuteAsync_Should_ExpireAtNextGuatemalaDay_WhenRangeEndsToday()
    {
        FakeBanguatSoapClient soap = new(Rows(RangeOperation));

        await CreateSlice(soap).ExecuteAsync("18", from: "2026-09-15", to: "2026-09-22");

        Assert.Equal(TimeSpan.FromHours(5), soap.LastCacheFor);
        Assert.NotEqual(CacheDurationDefaults.StableHistory, soap.LastCacheFor);
    }

    [Fact]
    public async Task ExecuteAsync_Should_TagActivityWithCurrencyAndSinceDate()
    {
        FakeBanguatSoapClient soap = new(Rows(SinceOperation));
        using ListenedActivity probe = new();
        Activity? activity = probe.Activity;

        await CreateSlice(soap).ExecuteAsync("18", "2026-08-17");

        Assert.Equal(18, activity!.GetTagItem("banguat.currency"));
        Assert.Equal("2026-08-17", activity.GetTagItem("banguat.date.since"));
        Assert.Null(activity.GetTagItem("banguat.date.from"));
    }

    [Fact]
    public async Task ExecuteAsync_Should_TagActivityWithCurrencyAndRangeDates()
    {
        FakeBanguatSoapClient soap = new(Rows(RangeOperation));
        using ListenedActivity probe = new();
        Activity? activity = probe.Activity;

        await CreateSlice(soap).ExecuteAsync("18", from: "2026-08-01", to: "2026-08-03");

        Assert.Equal(18, activity!.GetTagItem("banguat.currency"));
        Assert.Equal("2026-08-01", activity.GetTagItem("banguat.date.from"));
        Assert.Equal("2026-08-03", activity.GetTagItem("banguat.date.to"));
        Assert.Null(activity.GetTagItem("banguat.date.since"));
    }

    private static Task<Result<GetRateHistory.Response>> ExecuteFor(
        FakeBanguatSoapClient soap, string operation, string currency = "18")
    {
        return operation == SinceOperation
            ? CreateSlice(soap).ExecuteAsync(currency, since: "2026-08-17")
            : CreateSlice(soap).ExecuteAsync(currency, from: "2026-08-01", to: "2026-08-03");
    }

    // Owns the source, listener and activity so a test disposes all three.
    private sealed class ListenedActivity : IDisposable
    {
        private readonly ActivitySource _source = new(BanguatExchangeRatesDiagnostics.ActivitySourceName);
        private readonly ActivityListener _listener = new()
        {
            ShouldListenTo = source => source.Name == BanguatExchangeRatesDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };

        public ListenedActivity()
        {
            ActivitySource.AddActivityListener(_listener);
            Activity = _source.StartActivity("Probe");
        }

        public Activity? Activity { get; }

        public void Dispose()
        {
            Activity?.Dispose();
            _listener.Dispose();
            _source.Dispose();
        }
    }
}