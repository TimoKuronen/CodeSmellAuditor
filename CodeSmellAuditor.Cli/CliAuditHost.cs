using System.Threading.Channels;
using CodeSmellAuditor.Core;
using Spectre.Console;

namespace CodeSmellAuditor.Cli;

/// <summary>
/// Console front end for audits: shows a spinner until the model answers, then streams the reply.
/// </summary>
public sealed class CliAuditHost
{
    private readonly AuditEngine _engine;
    private readonly RuleSetLoader _ruleSets;
    private readonly ISourceFileStore _sourceFiles;
    private readonly IAnsiConsole _console;

    public CliAuditHost(AuditEngine engine, RuleSetLoader ruleSets, ISourceFileStore sourceFiles, IAnsiConsole console)
    {
        _engine = engine;
        _ruleSets = ruleSets;
        _sourceFiles = sourceFiles;
        _console = console;
    }

    public async Task<AuditRunResult> RunAsync(
        string rulesPath,
        string targetsPath,
        string? stackName = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AuditRule> rules = await _ruleSets.LoadAsync(rulesPath, stackName);
        PrintRulesLoaded(rules);

        IReadOnlyList<string> targetFiles = _sourceFiles.EnumerateTargetFiles(targetsPath);
        if (targetFiles.Count == 0)
        {
            _console.MarkupLine("[bold yellow]WARNING:[/] No C# target files found.");
            AuditRunResult emptyResult = new(Array.Empty<FileAuditResult>());
            PrintBatchSummary(emptyResult);
            return emptyResult;
        }

        string reportsDirectoryPath = StorageLayout.ReportsDirectory(rulesPath);
        var fileResults = new List<FileAuditResult>();

        foreach (string filePath in targetFiles)
        {
            string fileName = Path.GetFileName(filePath);
            FileAuditResult result = await AuditFileWithStatusAsync(
                filePath,
                fileName,
                rules,
                reportsDirectoryPath,
                stackName,
                cancellationToken);

            PrintReportPath(result);
            fileResults.Add(result);
        }

        AuditRunResult runResult = new(fileResults);
        PrintBatchSummary(runResult);
        return runResult;
    }

    /// <summary>
    /// Audits one or more external .cs files in place. Rules load once; reports stay under auditor storage.
    /// </summary>
    public async Task<AuditRunResult> RunSniffAsync(
        string rulesPath,
        IReadOnlyList<string> filePaths,
        string? stackName = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> absolutePaths = _sourceFiles.ResolveExistingCsPaths(
            filePaths,
            minimumCount: 1,
            commandName: "sniff");

        IReadOnlyList<AuditRule> rules = await _ruleSets.LoadAsync(rulesPath, stackName);
        PrintRulesLoaded(rules);

        string reportsDirectoryPath = StorageLayout.ReportsDirectory(rulesPath);
        var fileResults = new List<FileAuditResult>(absolutePaths.Count);

        foreach (string absolutePath in absolutePaths)
        {
            string fileName = Path.GetFileName(absolutePath);
            FileAuditResult result = await AuditFileWithStatusAsync(
                absolutePath,
                fileName,
                rules,
                reportsDirectoryPath,
                stackName,
                cancellationToken);

            PrintReportPath(result);
            fileResults.Add(result);
        }

        AuditRunResult runResult = new(fileResults);
        PrintBatchSummary(runResult);
        return runResult;
    }

    /// <summary>
    /// One combined architecture audit over multiple .cs files using Architecture rule packs.
    /// </summary>
    public async Task<AuditRunResult> RunSniffSystemAsync(
        string rulesPath,
        IReadOnlyList<string> filePaths,
        string? manifestPath,
        string? stackName = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> absolutePaths = _sourceFiles.ResolveExistingCsPaths(
            filePaths,
            minimumCount: 2,
            commandName: "sniff-system");

        string? manifestText = null;
        if (!string.IsNullOrWhiteSpace(manifestPath))
        {
            string absoluteManifest = Path.GetFullPath(manifestPath);
            if (!File.Exists(absoluteManifest))
            {
                throw new FileNotFoundException($"Manifest not found: {absoluteManifest}", absoluteManifest);
            }

            manifestText = await File.ReadAllTextAsync(absoluteManifest, cancellationToken);
            _console.MarkupLine($"[grey]Manifest:[/] [cyan]{Markup.Escape(absoluteManifest)}[/]");
        }

        IReadOnlyList<AuditRule> rules = await _ruleSets.LoadSystemAsync(rulesPath, stackName);
        PrintRulesLoaded(rules);

        string reportsDirectoryPath = StorageLayout.ReportsDirectory(rulesPath);
        string fileListLabel = string.Join(", ", absolutePaths.Select(Path.GetFileName));

        FileAuditResult systemResult = await StreamAuditAsync(
            "Auditing system...",
            $"SYSTEM AUDIT: {fileListLabel}",
            onToken => _engine.AuditSystemAsync(
                absolutePaths,
                manifestText,
                rules,
                reportsDirectoryPath,
                onToken,
                cancellationToken));

        PrintReportPath(systemResult);

        AuditRunResult runResult = new(new[] { systemResult });
        PrintBatchSummary(runResult);
        return runResult;
    }

    private Task<FileAuditResult> AuditFileWithStatusAsync(
        string filePath,
        string fileName,
        IReadOnlyList<AuditRule> rules,
        string reportsDirectoryPath,
        string? stackName,
        CancellationToken cancellationToken) =>
        StreamAuditAsync(
            $"Auditing [{fileName}]...",
            $"AUDIT: {fileName}",
            onToken => _engine.AuditFileAsync(
                filePath,
                rules,
                reportsDirectoryPath,
                onToken,
                stackName,
                cancellationToken));

    /// <summary>
    /// Runs one audit. Tokens pass through a channel so that none is printed while the spinner, which
    /// redraws its own line, is still on screen.
    /// </summary>
    private async Task<FileAuditResult> StreamAuditAsync(
        string status,
        string heading,
        Func<Action<string>, Task<FileAuditResult>> audit)
    {
        var tokens = Channel.CreateUnbounded<string>();
        _console.WriteLine();

        Task<FileAuditResult> auditTask = RunAuditAsync();
        bool hasTokens = await _console.Status()
            .Spinner(Spinner.Known.Dots2)
            .SpinnerStyle(Style.Parse("yellow bold"))
            .StartAsync(Markup.Escape(status), _ => tokens.Reader.WaitToReadAsync().AsTask());

        if (hasTokens)
        {
            _console.Write(new Rule($"[yellow]{Markup.Escape(heading)}[/]").LeftJustified());
            _console.WriteLine();

            await foreach (string token in tokens.Reader.ReadAllAsync())
            {
                _console.Profile.Out.Writer.Write(token);
            }
        }

        _console.WriteLine();
        _console.Write(new Rule().RuleStyle("grey"));
        _console.WriteLine();

        return await auditTask;

        async Task<FileAuditResult> RunAuditAsync()
        {
            try
            {
                return await audit(token => tokens.Writer.TryWrite(token));
            }
            finally
            {
                tokens.Writer.Complete();
            }
        }
    }

    private void PrintRulesLoaded(IReadOnlyList<AuditRule> rules)
    {
        _console.MarkupLine($"[bold green]Loaded {rules.Count} audit rules.[/]");
        foreach (AuditRule rule in rules)
        {
            _console.MarkupLine($" [grey]└──[/] [cyan]{Markup.Escape(rule.Name)}[/]");
        }

        _console.WriteLine();
    }

    private void PrintReportPath(FileAuditResult result)
    {
        if (string.IsNullOrEmpty(result.ReportPath))
        {
            _console.MarkupLine("[grey]└──[/] [yellow]No report saved (tool failure).[/]");
            if (!string.IsNullOrWhiteSpace(result.FailureReason))
            {
                _console.MarkupLine($"    [yellow]{Markup.Escape(result.FailureReason)}[/]");
            }

            _console.WriteLine();
            return;
        }

        _console.MarkupLine($"[grey]└── Report saved:[/] [underline cyan]{Markup.Escape(result.ReportPath)}[/]\n");
    }

    private void PrintBatchSummary(AuditRunResult result)
    {
        _console.WriteLine();
        _console.Write(new Rule("[bold]Batch summary[/]").RuleStyle("grey"));
        _console.WriteLine(BatchRunSummary.Format(result));
        _console.WriteLine();
    }
}
