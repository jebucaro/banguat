using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Common;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class CliErrorTests
{
    public static TheoryData<Error, int, string> Mappings()
    {
        return new TheoryData<Error, int, string>
        {
            { BanguatErrors.UnknownCurrency("zzz", null), ExitCodes.Usage, "currencies" },
            { BanguatErrors.UnknownCurrencyCode(840), ExitCodes.Usage, "currencies" },
            { BanguatErrors.InvalidDate("since", "x"), ExitCodes.Usage, "rate history --since <yyyy-MM-dd>" },
            { BanguatErrors.DateInFuture(), ExitCodes.Usage, "rate history --since <yyyy-MM-dd>" },
            {
                BanguatErrors.DateBeforeEarliest(new DateOnly(1989, 11, 6)), ExitCodes.Usage,
                "rate history --since <yyyy-MM-dd>"
            },
            {
                BanguatErrors.InvalidHistoryRange(), ExitCodes.Usage,
                "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd>"
            },
            {
                BanguatErrors.InvalidDateRange(), ExitCodes.Usage,
                "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd>"
            },
            {
                BanguatErrors.DateRangeTooLong(366), ExitCodes.Usage,
                "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd>"
            },
            { BanguatErrors.Timeout(), ExitCodes.Failure, "Run the same command again in a few seconds." },
            { BanguatErrors.Unavailable(), ExitCodes.Failure, "Run the same command again in a few seconds." },
            { BanguatErrors.TransportFailure(), ExitCodes.Failure, "Run the same command again in a few seconds." },
            { BanguatErrors.SoapFault(), ExitCodes.Failure, "Run the same command again in a few seconds." }
        };
    }

    [Theory]
    [MemberData(nameof(Mappings))]
    public void From_Should_MapTheLibraryErrorToAnExitCodeAndACommandHelp(Error error, int exitCode, string help)
    {
        CliError mapped = CliError.From(error);

        Assert.Equal(exitCode, mapped.ExitCode);
        Assert.Equal(help, mapped.Help);
        Assert.Equal(error.Description, mapped.Message);
    }
}