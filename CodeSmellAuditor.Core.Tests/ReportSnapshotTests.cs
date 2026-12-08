using System.Text.RegularExpressions;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public sealed class ReportSnapshotTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("codesmell-report-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task FileAudit_ReportAndSidecar()
    {
        string path = Write("Sample.cs", "public class Sample\n{\n    // TODO: finish\n    public int Count { get; set; }\n}\n");
        const string critique = """
            # Audit Report: Sample.cs

            Status: COMPLIANT
            Score: 70

            ## Top Findings
            - [F1] Line: 9 | Rule: rule.mdc | Fix: mechanical
              Evidence: `public int Count { get; set; }`
              Issue: Count is publicly settable.
            - [F2] Line: 2 | Rule: rule.mdc | Fix: judgment
              Evidence: `private static int hidden = 0;`
              Issue: Invented member.

            ## Recommended Next Step
            Make Count read-only.
            """;

        FileAuditResult result = await CreateEngine(critique).AuditFileAsync(path, [], _folder);

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);
        VerifyOutput("file-audit", result);
    }

    [Fact]
    public async Task SystemAudit_ReportAndSidecar()
    {
        string core = Write("Core.cs", "public class Core\n{\n    private readonly Ui ui = new Ui();\n}\n");
        string ui = Write("Ui.cs", "public class Ui { }\n");
        const string critique = """
            # System Audit Report

            Status: REVIEW REQUIRED
            Score: 60

            ## Cross-File Findings
            - [F1] File: Core.cs | Line: 3 | Rule: arch.mdc | Fix: judgment
              Evidence: `private readonly Ui ui = new Ui();`
              Issue: Core constructs Ui.

            ## Recommended Next Step
            Invert the dependency.
            """;

        FileAuditResult result = await CreateEngine(critique).AuditSystemAsync([core, ui], null, [], _folder);

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);
        VerifyOutput("system-audit", result);
    }

    private static AuditEngine CreateEngine(string critique) =>
        new(new MarkdownRuleRepository(), new StubOrchestrator(critique));

    private static void VerifyOutput(string name, FileAuditResult result)
    {
        string sidecarPath = AuditSummaryFormatter.GetSummaryPath(result.ReportPath);
        Snapshot.Matches($"{name}-report", ScrubTime(File.ReadAllText(result.ReportPath)));
        Snapshot.Matches($"{name}-sidecar", ScrubTime(File.ReadAllText(sidecarPath)));
    }

    private static string ScrubTime(string text)
    {
        string withoutStamp = Regex.Replace(text, @"\d{8}_\d{6}", "{timestamp}");
        return Regex.Replace(withoutStamp, @"\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}", "{date}");
    }

    private string Write(string fileName, string content)
    {
        string path = Path.Combine(_folder, fileName);
        File.WriteAllText(path, content);
        return path;
    }

    private sealed class StubOrchestrator(string critique) : IAiOrchestrator
    {
        private static readonly AuditTokenUsage Usage = new(PromptTokens: 3000, OutputTokens: 400, PromptChars: 12500, NumCtx: 8192);

        public Task<AuditReport> AnalyzeCodeAsync(
            SourceFile file,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AuditReport.FromParsedStatus(file.FilePath, critique, usage: Usage));

        public Task<AuditReport> AnalyzeSystemAsync(
            IReadOnlyList<SourceFile> files,
            string? manifestText,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AuditReport.FromParsedStatus(SystemAuditIdentity.ReportBaseName, critique, usage: Usage));
    }
}
