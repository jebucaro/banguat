namespace Banguat.ExchangeRates.Cli.Errors;

// Only where CliFx itself prints help or version: a word after the switch is read as its bool value and fails, and
// --version after a command name is an unknown option. One bad switch spoils the call even if another is fine, so
// `rate --help extra --help` is not a request. Probed against CliFx 3.0.1; probe again after a CliFx upgrade.
internal static class HelpOrVersionRequest
{
    internal static bool IsRequested(IReadOnlyList<string> args)
    {
        bool requested = false;

        for (int index = 0; index < args.Count; index++)
        {
            bool isHelp = UsageErrorTranslator.IsHelp(args[index]);

            if (!isHelp && !IsVersion(args[index]))
            {
                continue;
            }

            if (index < args.Count - 1 && !UsageErrorTranslator.IsOption(args[index + 1]))
            {
                return false;
            }

            // CliFx only prints the version for a --version in front.
            requested |= isHelp || index == 0;
        }

        return requested;
    }

    private static bool IsVersion(string token)
    {
        return string.Equals(token, "--version", StringComparison.OrdinalIgnoreCase);
    }
}