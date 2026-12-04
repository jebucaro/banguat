using System.Buffers;

namespace Banguat.ExchangeRates.Cli.Errors;

// Help gets pasted into a shell, so quote when needed.
internal static class CommandText
{
    private static readonly SearchValues<char> ShellCharacters = SearchValues.Create(" \t'\"$&;|()<>*?`\\!#~");

    public static string Quote(string value)
    {
        return value.AsSpan().ContainsAny(ShellCharacters) ? $"'{value.Replace("'", "'\\''")}'" : value;
    }
}