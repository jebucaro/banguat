using System.Text.RegularExpressions;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Output;
using CliFx.Binding;

namespace Banguat.ExchangeRates.Cli.Errors;

// CliFx decides what's valid, we just reword its rejection. Unknown messages only get vaguer wording.
internal static partial class UsageErrorTranslator
{
    private const int MaxEchoLength = 32;

    private const string ProgramName = "banguat-exchangerates-cli";

    // Flags an agent is likely to guess.
    private static readonly Dictionary<string, string> AlternativeFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["--format"] = "--output", ["--date"] = "--since", ["--start"] = "--from", ["--end"] = "--to"
    };

    // Our only own check, CliFx would print the version for a typo followed by --version.
    public static CliError? FindUnknownCommand(
        IReadOnlyList<CommandDescriptor> commands, IReadOnlyList<string> args)
    {
        List<string> words = args.TakeWhile(arg => !IsOption(arg)).ToList();

        if (words.Count == 0 || args.Any(IsHelp) || Named(commands).Any(command => StartsWith(words, command)))
        {
            return null;
        }

        string names = string.Join(", ", Named(commands).Select(command => command.Name));

        return CliError.Usage($"Unknown command '{Echo(words[0])}'.", $"Valid commands: {names}.");
    }

    public static CliError Translate(
        IReadOnlyList<CommandDescriptor> commands, IReadOnlyList<string> args, string cliFxError)
    {
        CommandDescriptor command = FindCommand(commands, args);
        List<CommandOptionDescriptor> options = command.Inputs.OfType<CommandOptionDescriptor>().ToList();

        // --help and --version are switches, so a word after them fails to parse as a bool.
        if (cliFxError.Contains("valid Boolean", StringComparison.Ordinal))
        {
            return WordAfterHelpOrVersion(commands, args);
        }

        CliError? error = FindJoinedValue(command, options, args);

        if (error is null && cliFxError.Contains(RequiredValueConverter.Message, StringComparison.Ordinal))
        {
            error = FindMissingValue(command, options, args);
        }

        if (error is null && cliFxError.Contains("Unrecognized option", StringComparison.Ordinal))
        {
            error = FindUnknownFlag(command, options, args);
        }

        if (error is null && cliFxError.Contains("Expected a single argument", StringComparison.Ordinal))
        {
            error = FindRepeatedFlag(command, options, args)
                    ?? FindUnexpectedArgument(commands, command, options, cliFxError, 1);
        }

        if (error is null && cliFxError.Contains("Unrecognized parameter", StringComparison.Ordinal))
        {
            error = FindUnexpectedArgument(commands, command, options, cliFxError, 0);
        }

        return error ?? CliError.Usage($"Invalid arguments for '{NameOf(command)}'.", ValidFlagsHelp(command, options));
    }

    // CliFx prints any exception as ERROR and a stack trace. A value that fails to convert (a missing value, a word
    // after --help) comes out that way too, as a FormatException, but it's the caller's mistake.
    public static bool IsCrash(string cliFxError)
    {
        return cliFxError.StartsWith("ERROR", StringComparison.Ordinal)
               && !cliFxError.Contains("System.FormatException:", StringComparison.Ordinal);
    }

    // The command may not exist yet, so read --output from the args.
    public static OutputFormat ResolveFormat(IReadOnlyList<string> args, bool stdoutRedirected)
    {
        OutputFormat? requested = null;

        for (int index = 0; index < args.Count - 1; index++)
        {
            bool isOutputFlag = args[index] == "-o"
                                || string.Equals(args[index], "--output", StringComparison.OrdinalIgnoreCase);

            if (isOutputFlag && OutputFormatResolver.TryParse(args[index + 1], out OutputFormat parsed))
            {
                requested = parsed;
            }
        }

        return OutputFormatResolver.Resolve(requested, stdoutRedirected);
    }

    // The same pick CliFx makes: the longest name the leading words spell, else the home command.
    private static CommandDescriptor FindCommand(IReadOnlyList<CommandDescriptor> commands, IReadOnlyList<string> args)
    {
        List<string> words = args.TakeWhile(arg => !IsOption(arg)).ToList();

        return Named(commands)
                   .Where(command => StartsWith(words, command))
                   .MaxBy(command => command.Name!.Split(' ').Length)
               ?? commands.First(command => string.IsNullOrEmpty(command.Name));
    }

    private static CliError WordAfterHelpOrVersion(
        IReadOnlyList<CommandDescriptor> commands, IReadOnlyList<string> args)
    {
        CommandDescriptor? meant = Named(commands)
            .OrderByDescending(command => command.Name!.Length)
            .FirstOrDefault(command => Enumerable.Range(0, args.Count)
                .Any(start => StartsWith(args.Skip(start).ToList(), command)));

        return CliError.Usage(
            "Unexpected argument for --help or --version.",
            meant is null ? "--help" : $"{meant.Name} --help");
    }

    // Common habits CliFx doesn't read.
    private static CliError? FindJoinedValue(
        CommandDescriptor command, List<CommandOptionDescriptor> options, IReadOnlyList<string> args)
    {
        foreach (string arg in args.Where(IsOption))
        {
            bool isLong = arg.StartsWith("--", StringComparison.Ordinal);
            int split = isLong ? arg.IndexOf('=') : 2;

            if (split < 0 || arg.Length <= split || FindOption(options, arg[..split]) is not { } option
                || IsSwitch(option))
            {
                continue;
            }

            string flag = arg[..split];
            string value = arg[split..].TrimStart('=');
            string help = isLong
                ? $"Use '{Echo(flag)} {Echo(value)}' (space, not '=')."
                : $"Use '{flag} {Echo(value)}' (a space after the flag).";

            return CliError.Usage($"Flag {Echo(arg)} for '{NameOf(command)}' is not supported.", help);
        }

        return null;
    }

    private static CliError? FindMissingValue(
        CommandDescriptor command, List<CommandOptionDescriptor> options, IReadOnlyList<string> args)
    {
        for (int index = 0; index < args.Count; index++)
        {
            if (!IsOption(args[index]) || FindOption(options, args[index]) is not { } option || IsSwitch(option))
            {
                continue;
            }

            bool hasValue = index + 1 < args.Count && !IsOption(args[index + 1])
                                                   && !string.IsNullOrWhiteSpace(args[index + 1]);

            if (!hasValue)
            {
                return CliError.Usage(
                    $"Flag --{option.Name} for '{NameOf(command)}' needs a value.",
                    WithPlaceholder(command, option, args, index));
            }
        }

        return null;
    }

    // Keep the rest of the line, so filling in the value runs the same query.
    private static string WithPlaceholder(
        CommandDescriptor command, CommandOptionDescriptor option, IReadOnlyList<string> args, int flagIndex)
    {
        int nameWords = string.IsNullOrEmpty(command.Name) ? 0 : command.Name.Split(' ').Length;
        bool blankFollows = flagIndex + 1 < args.Count && string.IsNullOrWhiteSpace(args[flagIndex + 1]);

        IEnumerable<string> before = args.Take(flagIndex).Skip(nameWords).Select(CommandText.Quote);
        IEnumerable<string> after = args.Skip(flagIndex + (blankFollows ? 2 : 1)).Select(CommandText.Quote);

        return string.Join(' ', [NameOf(command), .. before, $"--{option.Name}", "<value>", .. after]);
    }

    private static CliError? FindUnknownFlag(
        CommandDescriptor command, List<CommandOptionDescriptor> options, IReadOnlyList<string> args)
    {
        string? flag = args.Where(IsOption).FirstOrDefault(arg => FindOption(options, arg) is null);

        if (flag is null)
        {
            return null;
        }

        string help = AlternativeFlags.TryGetValue(flag, out string? alternative)
                      && FindOption(options, alternative) is not null
            ? $"Use {alternative} instead of {flag}. {ValidFlagsHelp(command, options)}"
            : ValidFlagsHelp(command, options);

        return CliError.Usage($"Unknown flag {Echo(flag)} for '{NameOf(command)}'.", help);
    }

    private static CliError? FindRepeatedFlag(
        CommandDescriptor command, List<CommandOptionDescriptor> options, IReadOnlyList<string> args)
    {
        string? repeated = args.Where(IsOption)
            .Where(arg => FindOption(options, arg) is not null)
            .GroupBy(arg => FindOption(options, arg))
            .Where(group => group.Count() > 1)
            .Select(group => group.Last())
            .FirstOrDefault();

        return repeated is null
            ? null
            : CliError.Usage(
                $"Flag {Echo(repeated)} was given more than once for '{NameOf(command)}'.",
                $"Pass {Echo(repeated)} a single time.");
    }

    // CliFx lists the leftovers as <value> <value>.
    private static CliError? FindUnexpectedArgument(
        IReadOnlyList<CommandDescriptor> commands,
        CommandDescriptor command,
        List<CommandOptionDescriptor> options,
        string cliFxError,
        int position)
    {
        MatchCollection values = ListedValue().Matches(cliFxError);

        if (values.Count <= position)
        {
            return null;
        }

        List<string?> subcommands = Named(commands)
            .Where(other => other.Name!.StartsWith($"{command.Name} ", StringComparison.Ordinal))
            .Select(other => other.Name)
            .ToList();
        string help = ValidFlagsHelp(command, options);

        if (subcommands.Count > 0)
        {
            help = $"{help} Subcommands: {string.Join(", ", subcommands)}.";
        }

        return CliError.Usage(
            $"Unexpected argument '{Echo(values[position].Groups[1].Value)}' for '{NameOf(command)}'.", help);
    }

    private static IEnumerable<CommandDescriptor> Named(IReadOnlyList<CommandDescriptor> commands)
    {
        return commands.Where(command => !string.IsNullOrEmpty(command.Name));
    }

    private static bool StartsWith(IReadOnlyList<string> words, CommandDescriptor command)
    {
        string[] name = command.Name!.Split(' ');

        return words.Count >= name.Length
               && words.Take(name.Length).SequenceEqual(name, StringComparer.OrdinalIgnoreCase);
    }

    private static string ValidFlagsHelp(CommandDescriptor command, List<CommandOptionDescriptor> options)
    {
        string flags = string.Join(", ", options.Select(DescribeFlag));

        return $"Valid flags for '{NameOf(command)}': {flags}.";
    }

    private static string DescribeFlag(CommandOptionDescriptor option)
    {
        string name = $"--{option.Name}";

        return option.ShortName is { } shortName ? $"{name} (-{shortName})" : name;
    }

    private static string NameOf(CommandDescriptor command)
    {
        return string.IsNullOrEmpty(command.Name) ? ProgramName : command.Name;
    }

    // Same as CliFx, long names in any case and short ones exact.
    private static CommandOptionDescriptor? FindOption(List<CommandOptionDescriptor> options, string flag)
    {
        if (!flag.StartsWith("--", StringComparison.Ordinal))
        {
            return options.FirstOrDefault(option => flag.Length == 2 && option.ShortName == flag[1]);
        }

        string name = flag[2..];

        return options.FirstOrDefault(option =>
            string.Equals(option.Name, name, StringComparison.OrdinalIgnoreCase)
            || (name.Length == 1 && option.ShortName == name[0]));
    }

    private static bool IsSwitch(CommandOptionDescriptor option)
    {
        return option.Property.Type == typeof(bool);
    }

    // "-5" is a value, CliFx reads it that way too.
    internal static bool IsOption(string token)
    {
        if (token.StartsWith("--", StringComparison.Ordinal))
        {
            return token.Length > 2;
        }

        return token.Length > 1 && token[0] == '-' && char.IsLetter(token[1]);
    }

    internal static bool IsHelp(string token)
    {
        return token == "-h" || string.Equals(token, "--help", StringComparison.OrdinalIgnoreCase);
    }

    private static string Echo(string value)
    {
        return value.Length > MaxEchoLength ? value[..MaxEchoLength] + "..." : value;
    }

    [GeneratedRegex("<(.*?)>")]
    private static partial Regex ListedValue();
}