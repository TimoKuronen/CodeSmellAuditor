namespace CodeSmellAuditor.Core;

/// <summary>
/// The audit pipeline: reads the sources, runs the model, grounds its findings and hands the report
/// to the writer. Batch presentation (spinners, streaming layout) belongs in Cli.
/// </summary>
public sealed class AuditEngine
{
    private readonly IAiOrchestrator _aiService;
    private readonly ISourceFileStore _sourceFiles;
    private readonly IReportWriter _reportWriter;

    public AuditEngine(IAiOrchestrator aiService, ISourceFileStore sourceFiles, IReportWriter reportWriter)
    {
        _aiService = aiService;
        _sourceFiles = sourceFiles;
        _reportWriter = reportWriter;
    }

    public async Task<FileAuditResult> AuditFileAsync(
        string filePath,
        IReadOnlyList<AuditRule> rules,
        string reportsDirectoryPath,
        Action<string>? onTokenReceived = null,
        string? stackName = null,
        CancellationToken cancellationToken = default)
    {
        SourceFile currentTarget = await _sourceFiles.ReadAsync(filePath, cancellationToken);
        string fileName = Path.GetFileName(currentTarget.FilePath);

        AuditReport auditReport = await _aiService.AnalyzeCodeAsync(
            currentTarget,
            rules,
            token => onTokenReceived?.Invoke(token),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        return await ToFileAuditResultAsync(
            fileName,
            fileName,
            auditReport,
            new[] { currentTarget },
            AuditPromptBuilder.FindingsHeading,
            reportsDirectoryPath,
            preChecks: SourcePreChecks.Run(currentTarget, stackName));
    }

    public async Task<FileAuditResult> AuditSystemAsync(
        IReadOnlyList<string> filePaths,
        string? manifestText,
        IReadOnlyList<AuditRule> rules,
        string reportsDirectoryPath,
        Action<string>? onTokenReceived = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> absolutePaths = _sourceFiles.ResolveExistingCsPaths(
            filePaths,
            minimumCount: 2,
            commandName: "System audit");

        var sources = new List<SourceFile>(absolutePaths.Count);
        foreach (string absolutePath in absolutePaths)
        {
            sources.Add(await _sourceFiles.ReadAsync(absolutePath, cancellationToken));
        }

        AuditReport auditReport = await _aiService.AnalyzeSystemAsync(
            sources,
            manifestText,
            rules,
            token => onTokenReceived?.Invoke(token),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        string targetLabel = string.Join(", ", sources.Select(source => Path.GetFileName(source.FilePath)));
        return await ToFileAuditResultAsync(
            SystemAuditIdentity.ReportBaseName,
            SystemAuditIdentity.ReportBaseName + ".cs",
            auditReport,
            sources,
            SystemAuditPromptBuilder.FindingsHeading,
            reportsDirectoryPath,
            targetLabel);
    }

    private async Task<FileAuditResult> ToFileAuditResultAsync(
        string resultFileName,
        string reportBaseFileName,
        AuditReport auditReport,
        IReadOnlyList<SourceFile> sources,
        string findingsHeading,
        string reportsDirectoryPath,
        string? targetFileLabel = null,
        IReadOnlyList<PreCheckFinding>? preChecks = null)
    {
        if (auditReport.IsFailure)
        {
            string reason = string.Join(
                " ",
                auditReport.MarkdownCritique
                    .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.TrimStart('#', ' ')));
            return new FileAuditResult(resultFileName, string.Empty, AuditOutcome.Failed, reason);
        }

        AuditGrounding grounding = AuditGrounding.Evaluate(
            auditReport.MarkdownCritique,
            findingsHeading,
            sources,
            auditReport.Truncated);

        // Pre-check findings are exact, so they hold the run at review required even when the model passes.
        if (preChecks is { Count: > 0 } && grounding.Outcome == AuditOutcome.Passed)
        {
            grounding = grounding with { Outcome = AuditOutcome.ReviewRequired };
        }

        string markdownContent = auditReport.MarkdownCritique.TrimEnd() + "\n\n"
            + (preChecks is null ? string.Empty : AuditSummaryFormatter.BuildPreCheckSection(preChecks) + "\n")
            + AuditSummaryFormatter.BuildMarkdownSection(grounding);

        string targetLabel = targetFileLabel ?? reportBaseFileName;
        string writtenFilePath = await _reportWriter.WriteAsync(new ReportDocument(
            reportsDirectoryPath,
            reportBaseFileName,
            targetLabel,
            markdownContent,
            reportFileName => AuditSummaryFormatter.BuildJson(
                targetLabel,
                reportFileName,
                grounding,
                auditReport.Usage,
                preChecks)));

        return new FileAuditResult(resultFileName, writtenFilePath, grounding.Outcome);
    }
}
