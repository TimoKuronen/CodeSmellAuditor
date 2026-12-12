using CodeSmellAuditor.Core;
using CodeSmellAuditor.Fix;
using CodeSmellAuditor.Infrastructure;
using Spectre.Console;

namespace CodeSmellAuditor.Cli;

/// <summary>
/// Runs one command line: parses it, checks the storage folders, composes the hosts and maps the result
/// to a process exit code. Ctrl+C cancels the run cleanly.
/// </summary>
public static class CliApplication
{
    public static async Task<int> RunAsync(string[] args, IAnsiConsole console)
    {
        CliArgs cliArgs;
        try
        {
            cliArgs = CliArgs.Parse(args);
        }
        catch (ArgumentException ex)
        {
            return ReportError(console, ex.Message);
        }

        using var cancellation = new ConsoleCancellation();
        try
        {
            return cliArgs.Mode == CliMode.Fix
                ? await RunFixAsync(cliArgs, console, cancellation.Token)
                : await RunAuditAsync(cliArgs, console, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            console.MarkupLine("\n[yellow]Cancelled.[/]");
            return ConsoleCancellation.ExitCode;
        }
        catch (Exception ex) when (IsUsageError(ex, cliArgs.Mode))
        {
            return ReportError(console, ex.Message);
        }
    }

    private static Task<int> RunFixAsync(CliArgs cliArgs, IAnsiConsole console, CancellationToken cancellationToken) =>
        new CliFixHost(new FixEngine(FixerRegistry.CreateDefault()), console).RunAsync(cliArgs, cancellationToken);

    private static async Task<int> RunAuditAsync(CliArgs cliArgs, IAnsiConsole console, CancellationToken cancellationToken)
    {
        AppConfiguration appConfig = AppConfiguration.Resolve(
            cliArgs.Storage,
            cliArgs.Model,
            cliArgs.Stack,
            Environment.GetEnvironmentVariable,
            AppContext.BaseDirectory);

        if (!Directory.Exists(appConfig.RulesPath))
        {
            return ReportMissingFolder(console, cliArgs, "Rules", appConfig.StoragePath);
        }

        if (cliArgs.Mode == CliMode.Batch && !Directory.Exists(appConfig.TargetsPath))
        {
            return ReportMissingFolder(console, cliArgs, "Targets", appConfig.StoragePath);
        }

        AuditConfiguration auditConfig = cliArgs.Mode == CliMode.SniffSystem
            ? appConfig.ForSystemAudit()
            : appConfig.ForFileAudit();

        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri(auditConfig.OllamaBaseAddress),
            Timeout = TimeSpan.FromMinutes(10)
        };

        var sourceFiles = new FileSystemSourceFiles();
        var engine = new AuditEngine(
            new OllamaAiOrchestrator(new OllamaChatClient(httpClient), auditConfig),
            sourceFiles,
            new ReportWriter(TimeProvider.System));
        var host = new CliAuditHost(engine, new RuleSetLoader(new MarkdownRuleRepository()), sourceFiles, console);

        if (!string.IsNullOrWhiteSpace(appConfig.Stack))
        {
            console.MarkupLine($"[grey]Stack pack:[/] [cyan]{Markup.Escape(appConfig.Stack)}[/]");
        }

        AuditRunResult result = cliArgs.Mode switch
        {
            CliMode.Batch => await host.RunAsync(appConfig.RulesPath, appConfig.TargetsPath, appConfig.Stack, cancellationToken),
            CliMode.SniffSystem => await host.RunSniffSystemAsync(
                appConfig.RulesPath, cliArgs.SniffPaths, cliArgs.Manifest, appConfig.Stack, cancellationToken),
            _ => await host.RunSniffAsync(appConfig.RulesPath, cliArgs.SniffPaths, appConfig.Stack, cancellationToken)
        };

        if (cliArgs.Mode == CliMode.Batch)
        {
            console.MarkupLine(
                result.AllPassed
                    ? "[bold green]Batch processing complete.[/]"
                    : "[bold yellow]Batch processing complete with failures.[/]");
            WaitForEnterIfInteractive(console, cliArgs);
        }

        return result.ExitCode;
    }

    private static bool IsUsageError(Exception ex, CliMode mode) =>
        ex is FileNotFoundException or ArgumentException or DirectoryNotFoundException
        || (ex is InvalidOperationException && mode != CliMode.Fix);

    private static int ReportError(IAnsiConsole console, string message)
    {
        console.MarkupLine($"[bold red]ERROR:[/] {Markup.Escape(message)}");
        return 2;
    }

    private static int ReportMissingFolder(IAnsiConsole console, CliArgs cliArgs, string folder, string storagePath)
    {
        console.MarkupLine($"[bold red]ERROR:[/] {folder} folder not found.");
        console.MarkupLine($"[grey]Looked in:[/] {Markup.Escape(storagePath)}");
        console.MarkupLine("[grey]Set CODESMELL_STORAGE or --storage, or run from the repo with WorkstationStorage present.[/]");
        WaitForEnterIfInteractive(console, cliArgs);
        return 2;
    }

    private static void WaitForEnterIfInteractive(IAnsiConsole console, CliArgs cliArgs)
    {
        if (cliArgs.NonInteractive || cliArgs.Mode is CliMode.Sniff or CliMode.SniffSystem)
        {
            return;
        }

        console.MarkupLine("[bold cyan]Press [[ENTER]] to exit...[/]");
        Console.ReadLine();
    }
}
