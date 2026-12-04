using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Cli.SkillInstallation;
using Banguat.ExchangeRates.Common;
using CliFx.Binding;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

[Command("skill install", Description = "Install the Banguat exchange rates skill for Claude Code.")]
public sealed partial class SkillInstallCommand(
    IAnsiConsole ansiConsole,
    IErrorReporter reporter,
    ICurrencyAliasCatalog aliasCatalog,
    string? localRoot = null,
    string? userRoot = null)
    : GuardedCommand(reporter)
{
    private static readonly TargetFailure NoHomeDirectory =
        new("no home directory", "Set HOME to an existing directory");

    private readonly string _localRoot = localRoot ?? Directory.GetCurrentDirectory();
    private readonly string _userRoot = userRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [CommandOption(
        "scope",
        Converter = typeof(RequiredValueConverter),
        Description = "Where to install: local (this repo's .claude/skills), user (~/.claude/skills), or both.")]
    public string Scope { get; set; } = "local";

    protected override ValueTask RunAsync()
    {
        // No --output here, errors use the default format.
        OutputFormat format = ResolveFormatLeniently();

        if (!TryParseScope(format, out InstallScope scope))
        {
            return default;
        }

        IReadOnlyList<SkillAssetFile> staticFiles = EmbeddedSkillLoader.Load();

        if (staticFiles.Count == 0)
        {
            Reporter.Report(
                CliError.Failure(
                    "No embedded skill files found. This build of the CLI is missing its skill content.",
                    "Reinstall the CLI, then run 'skill install' again."),
                format);
            return default;
        }

        List<SkillAssetFile> files = [.. staticFiles, AliasTableGenerator.Generate(aliasCatalog)];

        // Run every target first, so a failure prints alone with no prose around it.
        List<TargetOutcome> outcomes = ResolveRoots(scope)
            .Select(target => Install(target.Root, target.Label, files))
            .ToList();

        if (outcomes.Any(outcome => outcome.Failure is not null))
        {
            ReportFailures(outcomes, format);
            return default;
        }

        foreach (TargetOutcome outcome in outcomes)
        {
            WriteSuccess(outcome);
        }

        return default;
    }

    private bool TryParseScope(OutputFormat format, out InstallScope scope)
    {
        switch (Scope.ToLowerInvariant())
        {
            case "local":
                scope = InstallScope.Local;
                return true;
            case "user":
                scope = InstallScope.User;
                return true;
            case "both":
                scope = InstallScope.Both;
                return true;
            default:
                scope = InstallScope.Local;
                Reporter.Report(
                    CliError.Usage(
                        $"Invalid value for --scope: '{Scope}'. Expected one of: local, user, both.",
                        "skill install --scope local"),
                    format);
                return false;
        }
    }

    private (string Root, string Label)[] ResolveRoots(InstallScope scope)
    {
        (string Root, string Label) local = (_localRoot, $"./.claude/skills/{EmbeddedSkillLoader.SkillName}");
        (string Root, string Label) user = (_userRoot, $"~/.claude/skills/{EmbeddedSkillLoader.SkillName}");

        return scope switch
        {
            InstallScope.Local => [local],
            InstallScope.User => [user],
            _ => [local, user]
        };
    }

    private static TargetOutcome Install(string root, string label, List<SkillAssetFile> files)
    {
        // A missing HOME comes back empty, which would install into the current directory.
        if (!Path.IsPathFullyQualified(root))
        {
            return new TargetOutcome(label, null, NoHomeDirectory);
        }

        InstallResult result = SkillInstaller.Install(root, SkillLocation.Claude, EmbeddedSkillLoader.SkillName, files);

        if (!result.HasFailures)
        {
            return new TargetOutcome(label, result, null);
        }

        // A blocked folder fails every file the same way, the first one is enough.
        SkillFileFailure first = result.Failed[0];
        CliError.WriteDetails($"{first.RelativePath}: {first.Detail}");

        return new TargetOutcome(label, result, Describe(first.Reason));
    }

    private static TargetFailure Describe(SkillFailureReason reason)
    {
        return reason switch
        {
            SkillFailureReason.AccessDenied => new TargetFailure("access denied", "Check write permissions"),
            SkillFailureReason.PathBlocked =>
                new TargetFailure("a file is in the way", "Move the file that is in the way"),
            _ => new TargetFailure("could not write", "Check the disk and free space")
        };
    }

    // Skip Spectre, it wraps the line.
    private void WriteSuccess(TargetOutcome outcome)
    {
        InstallResult result = outcome.Result!;
        string line = result.HasChanges
            ? $"Installed skill to {outcome.Label} ({result.Written.Count} written, {result.Updated.Count} updated)."
            : $"{outcome.Label} is already up to date.";

        ansiConsole.Profile.Out.Writer.WriteLine(line);
    }

    private void ReportFailures(List<TargetOutcome> outcomes, OutputFormat format)
    {
        List<string> sentences = outcomes
            .Where(outcome => outcome.Failure is not null)
            .Select(outcome => $"Failed to install to {outcome.Label} ({outcome.Failure!.Reason}).")
            .ToList();
        sentences.AddRange(outcomes
            .Where(outcome => outcome.Failure is null)
            .Select(outcome => $"Installed: {outcome.Label}."));

        string fix = outcomes.First(outcome => outcome.Failure is not null).Failure!.Fix;

        Reporter.Report(
            CliError.Failure(
                string.Join(' ', sentences),
                $"{fix}, then run 'skill install --scope {Scope.ToLowerInvariant()}' again."),
            format);
    }

    private sealed record TargetFailure(string Reason, string Fix);

    private sealed record TargetOutcome(string Label, InstallResult? Result, TargetFailure? Failure);
}