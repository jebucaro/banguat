namespace Banguat.ExchangeRates.Cli.Errors;

public static class ExitCodes
{
    // Runtime trouble, like Banguat down or a file we can't write.
    public const int Failure = 1;

    // Bad input, retrying as is won't help.
    public const int Usage = 2;
}