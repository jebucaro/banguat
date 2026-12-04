using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Common;
using CliFx.Infrastructure;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

// Same collection as the other command tests, since they all touch the process-wide Environment.ExitCode.
[Collection("ConsoleOutRedirect")]
public class SkillInstallCommandTests
{
    private static string CreateTempDir()
    {
        string path = Path.Combine(Path.GetTempPath(), $"skill-install-cmd-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static string SkillMdPath(string root)
    {
        return Path.Combine(root, ".claude", "skills", "banguat-exchange-rates", "SKILL.md");
    }

    private static string KnownCurrenciesPath(string root)
    {
        return Path.Combine(root, ".claude", "skills", "banguat-exchange-rates", "known-currencies.md");
    }

    [Fact]
    public async Task ExecuteAsync_ScopeLocal_InstallsOnlyToLocalRoot()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "local"
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.True(File.Exists(SkillMdPath(localRoot)));
            Assert.False(File.Exists(SkillMdPath(userRoot)));
            Assert.Contains("./.claude/skills/banguat-exchange-rates", testConsole.Output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_InstallsGeneratedKnownCurrenciesFileWithBundledAliases()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "local"
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            string content = File.ReadAllText(KnownCurrenciesPath(localRoot));
            Assert.Contains("| USD | 2 |", content);
            Assert.Contains("| VES | 41 |", content);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_ScopeUser_InstallsOnlyToUserRoot()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "user"
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.False(File.Exists(SkillMdPath(localRoot)));
            Assert.True(File.Exists(SkillMdPath(userRoot)));
            Assert.Contains("~/.claude/skills/banguat-exchange-rates", testConsole.Output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_ScopeBoth_InstallsToBothRoots()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "both"
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.True(File.Exists(SkillMdPath(localRoot)));
            Assert.True(File.Exists(SkillMdPath(userRoot)));
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_SecondRunWithNoChanges_ReportsAlreadyUpToDate()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole firstConsole = new TestConsole().Width(200);
            SkillInstallCommand first =
                new(firstConsole, new ErrorReporter(firstConsole), new BundledCurrencyAliasCatalog(), localRoot,
                    userRoot)
                {
                    Scope = "local"
                };
            await first.ExecuteAsync(new FakeInMemoryConsole());

            TestConsole secondConsole = new TestConsole().Width(200);
            SkillInstallCommand second =
                new(secondConsole, new ErrorReporter(secondConsole), new BundledCurrencyAliasCatalog(), localRoot,
                    userRoot)
                {
                    Scope = "local"
                };
            await second.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Contains("already up to date", secondConsole.Output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenScopeInvalid_WritesErrorAndSetsExitCode()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "nowhere", IsOutputRedirected = () => false
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Contains("local, user, both", testConsole.Output);
            Assert.Contains("help: skill install --scope local", testConsole.Output);
            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenAFileCannotBeWritten_ReportsOneErrorForTheDirectoryAndExitsOne()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            // A file where .claude should go, so every file fails the same way.
            await File.WriteAllTextAsync(Path.Combine(localRoot, ".claude"), "not a directory");
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = "local", IsOutputRedirected = () => false
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
            Assert.Contains("error: Failed to install to ./.claude/skills/banguat-exchange-rates", testConsole.Output);
            Assert.Contains("(a file is in the way).", testConsole.Output);
            Assert.Contains("help: Move the file that is in the way", testConsole.Output);
            // The raw message would leak the full path.
            Assert.DoesNotContain(localRoot, testConsole.Output);
            Assert.Single(testConsole.Output.Split('\n'), line => line.Contains("error:"));
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenScopeIsMissing_ReportsAnUnexpectedErrorInsteadOfCrashing()
    {
        // CliFx rejects a valueless --scope first, this is the backstop.
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            TestConsole testConsole = new TestConsole().Width(200);
            SkillInstallCommand command =
                new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
                {
                    Scope = null!, IsOutputRedirected = () => false
                };

            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
            Assert.Contains("error: An unexpected error occurred.", testConsole.Output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
            Environment.ExitCode = 0;
        }
    }

    private static async Task<string> InstallAsync(string scope, string localRoot, string userRoot, int width = 400)
    {
        TestConsole testConsole = new TestConsole().Width(width);
        SkillInstallCommand command =
            new(testConsole, new ErrorReporter(testConsole), new BundledCurrencyAliasCatalog(), localRoot, userRoot)
            {
                Scope = scope, IsOutputRedirected = () => false
            };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        return testConsole.Output;
    }

    private static int Count(string text, string part)
    {
        return text.Split(part).Length - 1;
    }

    [Fact]
    public async Task ExecuteAsync_WhenBothTargetsFail_ReportsOneError()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(localRoot, ".claude"), "not a directory");
            await File.WriteAllTextAsync(Path.Combine(userRoot, ".claude"), "not a directory");

            string output = await InstallAsync("both", localRoot, userRoot);

            Assert.Equal(1, Count(output, "error:"));
            Assert.Equal(1, Count(output, "help:"));
            Assert.Contains("./.claude/skills/banguat-exchange-rates", output);
            Assert.Contains("~/.claude/skills/banguat-exchange-rates", output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenOneTargetFails_SaysWhichOneIsFine()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            await InstallAsync("local", localRoot, userRoot);
            await File.WriteAllTextAsync(Path.Combine(userRoot, ".claude"), "not a directory");

            string output = await InstallAsync("both", localRoot, userRoot);

            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
            Assert.Equal(1, Count(output, "error:"));
            Assert.Contains("Installed: ./.claude/skills/banguat-exchange-rates.", output);
            Assert.DoesNotContain("already up to date", output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
            Environment.ExitCode = 0;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative-home")]
    public async Task ExecuteAsync_WhenThereIsNoHomeDirectory_FailsWithoutWriting(string userRoot)
    {
        string localRoot = CreateTempDir();
        try
        {
            string output = await InstallAsync("user", localRoot, userRoot);

            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
            Assert.Contains("(no home directory).", output);
            Assert.Contains("help: Set HOME to an existing directory", output);
            Assert.False(Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), userRoot, ".claude")));
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_OnANarrowConsole_DoesNotWrapTheSuccessLine()
    {
        string localRoot = CreateTempDir();
        string userRoot = CreateTempDir();
        try
        {
            string output = await InstallAsync("local", localRoot, userRoot, width: 20);

            Assert.Contains("(3 written, 0 updated).", output);
        }
        finally
        {
            Directory.Delete(localRoot, true);
            Directory.Delete(userRoot, true);
        }
    }
}