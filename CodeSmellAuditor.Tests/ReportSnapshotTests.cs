using System.Text.RegularExpressions;
using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public sealed class ReportSnapshotTests : IDisposable
{
    private static readonly AuditTokenUsage Usage = new(PromptTokens: 3000, OutputTokens: 400, PromptChars: 12500, NumCtx: 8192);
    private readonly TempDirectory _folder = new("codesmell-report-");

    public void Dispose() => _folder.Dispose();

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

        FileAuditResult result = await CreateEngine(critique).AuditFileAsync(path, [], _folder.Root);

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

        FileAuditResult result = await CreateEngine(critique).AuditSystemAsync([core, ui], null, [], _folder.Root);

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);
        VerifyOutput("system-audit", result);
    }

    private static AuditEngine CreateEngine(string critique) =>
        TestAudit.Engine(new FakeAiOrchestrator(critique, usage: Usage));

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

    private string Write(string fileName, string content) => _folder.Write(fileName, content);
}
