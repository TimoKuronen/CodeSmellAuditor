using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Tests;

/// <summary>
/// Model that answers every request with the same critique and records the system audit input.
/// </summary>
internal sealed class FakeAiOrchestrator(string critique, bool truncated = false, AuditTokenUsage? usage = null) : IAiOrchestrator
{
    public int LastSystemFileCount { get; private set; }

    public string? LastManifestText { get; private set; }

    public Task<AuditReport> AnalyzeCodeAsync(
        SourceFile file,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default) =>
        Reply(file.FilePath, onTokenReceived);

    public Task<AuditReport> AnalyzeSystemAsync(
        IReadOnlyList<SourceFile> files,
        string? manifestText,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default)
    {
        LastSystemFileCount = files.Count;
        LastManifestText = manifestText;
        return Reply(SystemAuditIdentity.ReportBaseName, onTokenReceived);
    }

    private Task<AuditReport> Reply(string path, Action<string> onTokenReceived)
    {
        onTokenReceived(critique);
        return Task.FromResult(new AuditReport(path, critique, Truncated: truncated, Usage: usage));
    }
}
