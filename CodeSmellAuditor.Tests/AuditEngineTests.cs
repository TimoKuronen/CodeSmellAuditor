using System.Text.Json;
using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class AuditEngineTests
{
    private static readonly AuditRule[] Rules = [new("rule.mdc", "Use interfaces.")];

    [Fact]
    public async Task AuditFileAsync_WritesReportAndReturnsPassFailResult()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample { }");

        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: REVIEW REQUIRED"));

        string reportsPath = StorageLayout.ReportsDirectory(workspace.File("Rules"));

        FileAuditResult result = await engine.AuditFileAsync(filePath, Rules, reportsPath);

        Assert.Equal("Sample.cs", result.FileName);
        Assert.False(result.HasPassed);
        Assert.True(File.Exists(result.ReportPath));

        string reportFileName = Path.GetFileName(result.ReportPath);
        Assert.StartsWith("Sample_", reportFileName);
        Assert.EndsWith("_Critique.md", reportFileName);

        string savedReport = await File.ReadAllTextAsync(result.ReportPath);
        Assert.Contains("TargetFile: Sample.cs", savedReport);
        Assert.Contains("Status: REVIEW REQUIRED", savedReport);
    }

    [Fact]
    public async Task AuditSystemAsync_WritesCombinedReport()
    {
        using var workspace = new TempDirectory();

        string aPath = workspace.Write("A.cs", "class A {}");
        string bPath = workspace.Write("B.cs", "class B {}");

        var orchestrator = new FakeAiOrchestrator("Status: COMPLIANT\nScore: 90");
        AuditEngine engine = TestAudit.Engine(orchestrator);

        string reportsPath = StorageLayout.ReportsDirectory(workspace.File("Rules"));
        FileAuditResult result = await engine.AuditSystemAsync(
            new[] { aPath, bPath },
            "Core before UI",
            Rules,
            reportsPath);

        Assert.Equal(SystemAuditIdentity.ReportBaseName, result.FileName);
        Assert.True(result.HasPassed);
        Assert.True(File.Exists(result.ReportPath));
        Assert.Equal(2, orchestrator.LastSystemFileCount);
        Assert.Equal("Core before UI", orchestrator.LastManifestText);

        string savedReport = await File.ReadAllTextAsync(result.ReportPath);
        Assert.Contains("TargetFile: A.cs, B.cs", savedReport);
        Assert.Contains("Status: COMPLIANT", savedReport);
    }

    [Fact]
    public async Task AuditSystemAsync_ThrowsWhenFewerThanTwoFiles()
    {
        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            engine.AuditSystemAsync(
                new[] { "Only.cs" },
                null,
                Array.Empty<AuditRule>(),
                Path.GetTempPath()));
    }

    [Fact]
    public async Task AuditFileAsync_ToolFailure_SkipsReportPersist()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample { }");

        AuditEngine engine = TestAudit.Engine(new FailingAiOrchestrator());

        string reportsPath = StorageLayout.ReportsDirectory(workspace.File("Rules"));
        FileAuditResult result = await engine.AuditFileAsync(
            filePath,
            Rules,
            reportsPath);

        Assert.Equal(AuditOutcome.Failed, result.Outcome);
        Assert.Equal(string.Empty, result.ReportPath);
        Assert.Equal("Local Engine Failure Unavailable", result.FailureReason);
        Assert.False(Directory.Exists(reportsPath));
    }

    [Fact]
    public async Task AuditFileAsync_GroundsFindingsAndWritesSummarySidecar()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample\n{\n    public int Count { get; set; }\n}\n");

        string critique = """
            Status: COMPLIANT
            Score: 70

            ## Top Findings
            - [F1] Line: 3 | Rule: rule.mdc | Fix: mechanical
              Evidence: `public int Count { get; set; }`
              Issue: Count is publicly settable.
            - [F2] Line: 9
              Evidence: `private static int hidden = 0;`
              Issue: Invented member.
            """;

        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator(critique));

        FileAuditResult result = await engine.AuditFileAsync(
            filePath,
            Rules,
            StorageLayout.ReportsDirectory(workspace.File("Rules")));

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);

        string savedReport = await File.ReadAllTextAsync(result.ReportPath);
        Assert.Contains("## Grounding", savedReport);
        Assert.Contains("- F1 grounded - Sample.cs:3", savedReport);
        Assert.Contains("- F2 ungrounded - evidence not found in Sample.cs", savedReport);

        string summaryPath = AuditSummaryFormatter.GetSummaryPath(result.ReportPath);
        Assert.EndsWith("_Critique.summary.json", summaryPath);

        using var summary = JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
        JsonElement root = summary.RootElement;
        Assert.Equal(AuditSummaryFormatter.ContractVersion, root.GetProperty("contractVersion").GetInt32());
        Assert.Equal("COMPLIANT", root.GetProperty("modelStatus").GetString());
        Assert.Equal("REVIEW REQUIRED", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("grounded").GetInt32());
        Assert.Equal(1, root.GetProperty("ungrounded").GetInt32());
        Assert.Equal(Path.GetFileName(result.ReportPath), root.GetProperty("report").GetString());

        JsonElement first = root.GetProperty("findings")[0];
        Assert.Equal("F1", first.GetProperty("id").GetString());
        Assert.Equal(3, first.GetProperty("line").GetInt32());
        Assert.True(first.GetProperty("grounded").GetBoolean());
    }

    [Fact]
    public async Task AuditFileAsync_TruncatedFindings_ReportsReviewRequiredAndFlagsSidecar()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample { }\n");

        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT\n\n## Top Findings\n- [F1] Line: 1", truncated: true));

        FileAuditResult result = await engine.AuditFileAsync(
            filePath,
            Rules,
            StorageLayout.ReportsDirectory(workspace.File("Rules")));

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);
        Assert.Contains("Output limit reached", await File.ReadAllTextAsync(result.ReportPath));

        string summaryPath = AuditSummaryFormatter.GetSummaryPath(result.ReportPath);
        using var summary = JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
        Assert.True(summary.RootElement.GetProperty("findingsTruncated").GetBoolean());
    }

    [Fact]
    public async Task AuditFileAsync_PreCheckFinding_HoldsRunAtReviewRequiredWhenModelPasses()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample\n{\n    // TODO: finish\n}\n");

        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT\nScore: 90\n\n## Top Findings\n- None\n"));

        FileAuditResult result = await engine.AuditFileAsync(
            filePath,
            Rules,
            StorageLayout.ReportsDirectory(workspace.File("Rules")));

        Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);

        string savedReport = await File.ReadAllTextAsync(result.ReportPath);
        Assert.Contains("## Pre-checks", savedReport);
        Assert.Contains("- P1 wip-marker - line 3", savedReport);
        Assert.Contains("Final status: REVIEW REQUIRED", savedReport);

        using var summary = JsonDocument.Parse(
            await File.ReadAllTextAsync(AuditSummaryFormatter.GetSummaryPath(result.ReportPath)));
        Assert.Equal("REVIEW REQUIRED", summary.RootElement.GetProperty("status").GetString());
        Assert.Equal("COMPLIANT", summary.RootElement.GetProperty("modelStatus").GetString());
        JsonElement preCheck = summary.RootElement.GetProperty("preChecks")[0];
        Assert.Equal("wip-marker", preCheck.GetProperty("check").GetString());
        Assert.Equal(3, preCheck.GetProperty("line").GetInt32());
    }
}
