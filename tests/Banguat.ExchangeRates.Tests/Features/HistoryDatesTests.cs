using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests.Features;

public class HistoryDatesTests
{
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    [Theory]
    [InlineData("garbage", null, null, "since")]
    [InlineData(null, "2026-01-05", "garbage", "to")]
    [InlineData(null, "garbage", "2026-01-06", "from")]
    public void Parse_Should_ReturnInvalidDateNamingTheField(string? since, string? from, string? to, string name)
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse(since, from, to, Calendar);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.InvalidDate", result.Error.Code);
        Assert.Contains($"'{name}'", result.Error.Description);
    }

    [Fact]
    public void Parse_Should_Accept_SinceAlone()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse("2026-08-01", null, null, Calendar);

        Assert.True(result.IsSuccess);
        Assert.Equal((new DateOnly(2026, 8, 1), null, null), result.Value);
    }

    [Fact]
    public void Parse_Should_Accept_FromAndToTogether()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse(null, "2026-08-01", "2026-08-03", Calendar);

        Assert.True(result.IsSuccess);
        Assert.Equal((null, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 3)), result.Value);
    }

    [Fact]
    public void Parse_Should_TreatWhitespaceAsOmitted()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse("2026-08-01", " ", "", Calendar);

        Assert.True(result.IsSuccess);
        Assert.Equal((new DateOnly(2026, 8, 1), null, null), result.Value);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Parse_Should_ReturnInvalidHistoryRange_WhenDatesDoNotFormOneShape(
        bool sinceGiven, bool fromGiven, bool toGiven)
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result = HistoryDates.Parse(
            sinceGiven ? "2026-08-01" : null,
            fromGiven ? "2026-08-01" : null,
            toGiven ? "2026-08-03" : null,
            Calendar);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.InvalidHistoryRange", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void Parse_Should_RejectSince_BeforeEarliestDate()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse("0001-01-01", null, null, Calendar);

        Assert.Equal("Banguat.DateBeforeEarliest", result.Error.Code);
    }

    // "since" runs to today, so an old start date is as wide as a decades-long explicit range.
    [Fact]
    public void Parse_Should_RejectSince_WhenSpanExceedsMaxDays()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse("2020-01-01", null, null, Calendar);

        Assert.Equal("Banguat.DateRangeTooLong", result.Error.Code);
    }

    [Fact]
    public void Parse_Should_RejectRange_WhenToIsInTheFuture()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse(null, "2026-09-01", "2026-09-23", Calendar);

        Assert.Equal("Banguat.DateInFuture", result.Error.Code);
    }

    [Fact]
    public void Parse_Should_RejectRange_WhenToIsBeforeFrom()
    {
        Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> result =
            HistoryDates.Parse(null, "2026-08-03", "2026-08-01", Calendar);

        Assert.Equal("Banguat.InvalidDateRange", result.Error.Code);
    }
}