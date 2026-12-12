using System.Text.Json;
using CodeSmellAuditor.Core;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public class AuditEngineTests
{
    [Fact]
    public async Task AuditFileAsync_WritesReportAndReturnsPassFailResult()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string filePath = Path.Combine(targetsPath, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample { }");

            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("rule.mdc", "Use interfaces.")));
            AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: REVIEW REQUIRED"));

            IReadOnlyList<AuditRule> rules = await loader.LoadAsync(rulesPath);
            string reportsPath = StorageLayout.ReportsDirectory(rulesPath);

            FileAuditResult result = await engine.AuditFileAsync(filePath, rules, reportsPath);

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
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditSystemAsync_WritesCombinedReport()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string aPath = Path.Combine(targetsPath, "A.cs");
            string bPath = Path.Combine(targetsPath, "B.cs");
            await File.WriteAllTextAsync(aPath, "class A {}");
            await File.WriteAllTextAsync(bPath, "class B {}");

            var orchestrator = new FakeAiOrchestrator("Status: COMPLIANT\nScore: 90");
            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("arch.mdc", "Respect load order.")));
            AuditEngine engine = TestAudit.Engine(orchestrator);

            string reportsPath = StorageLayout.ReportsDirectory(rulesPath);
            FileAuditResult result = await engine.AuditSystemAsync(
                new[] { aPath, bPath },
                "Core before UI",
                await loader.LoadAsync(rulesPath),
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
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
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
    public void ResolveArchitectureRulesPath_AppendsArchitectureFolder()
    {
        string resolved = StorageLayout.ArchitectureRulesPath(@"D:\Storage\Rules");

        Assert.Equal(Path.Combine(@"D:\Storage\Rules", "Architecture"), resolved);
    }

    [Fact]
    public void ResolveStackRulesPath_AppendsStacksFolderAndName()
    {
        string resolved = StorageLayout.StackRulesPath(@"D:\Storage\Rules", "Unity");

        Assert.Equal(Path.Combine(@"D:\Storage\Rules", "Stacks", "Unity"), resolved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveStackRulesPath_RejectsEmptyName(string stackName)
    {
        Assert.Throws<ArgumentException>(() =>
            StorageLayout.StackRulesPath(@"D:\Storage\Rules", stackName));
    }

    [Theory]
    [InlineData("../Unity")]
    [InlineData("Unity/Extra")]
    [InlineData(@"Unity\Extra")]
    public void ResolveStackRulesPath_RejectsPathTraversal(string stackName)
    {
        Assert.Throws<ArgumentException>(() =>
            StorageLayout.StackRulesPath(@"D:\Storage\Rules", stackName));
    }

    [Fact]
    public async Task LoadRulesAsync_WithStack_ConcatenatesBaseAndStackRules()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(stackPath);

            await File.WriteAllTextAsync(
                Path.Combine(rulesPath, "base.mdc"),
                "Base rule body.");
            await File.WriteAllTextAsync(
                Path.Combine(stackPath, "unity.mdc"),
                "Unity rule body.");

            var loader = new RuleSetLoader(new MarkdownRuleRepository());

            IReadOnlyList<AuditRule> baseOnly = await loader.LoadAsync(rulesPath);
            IReadOnlyList<AuditRule> withStack = await loader.LoadAsync(rulesPath, "Unity");

            Assert.Single(baseOnly);
            Assert.Equal(2, withStack.Count);
            Assert.Contains(withStack, r => r.Name == "base.mdc");
            Assert.Contains(withStack, r => r.Name == "unity.mdc");
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task LoadRulesAsync_WithStack_UsesStackRootWhenProvided()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string architecturePath = Path.Combine(rulesPath, "Architecture");
            string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
            Directory.CreateDirectory(architecturePath);
            Directory.CreateDirectory(stackPath);

            await File.WriteAllTextAsync(
                Path.Combine(architecturePath, "arch.mdc"),
                "Architecture rule.");
            await File.WriteAllTextAsync(
                Path.Combine(stackPath, "unity.mdc"),
                "Unity rule.");

            var loader = new RuleSetLoader(new MarkdownRuleRepository());

            IReadOnlyList<AuditRule> rules = await loader.LoadAsync(
                architecturePath,
                "Unity",
                stackRootRulesPath: rulesPath);

            Assert.Equal(2, rules.Count);
            Assert.Contains(rules, r => r.Name == "arch.mdc");
            Assert.Contains(rules, r => r.Name == "unity.mdc");
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task LoadRulesAsync_WithMissingStack_Throws()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            Directory.CreateDirectory(rulesPath);

            var loader = new RuleSetLoader(new MarkdownRuleRepository());

            await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
                loader.LoadAsync(rulesPath, "Unity"));
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task LoadSystemRulesAsync_LoadsArchitectureAndOptionalStack()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string architecturePath = Path.Combine(rulesPath, "Architecture");
            string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
            Directory.CreateDirectory(architecturePath);
            Directory.CreateDirectory(stackPath);

            await File.WriteAllTextAsync(Path.Combine(architecturePath, "arch.mdc"), "Architecture rule.");
            await File.WriteAllTextAsync(Path.Combine(stackPath, "unity.mdc"), "Unity rule.");

            var loader = new RuleSetLoader(new MarkdownRuleRepository());

            IReadOnlyList<AuditRule> architectureOnly = await loader.LoadSystemAsync(rulesPath);
            IReadOnlyList<AuditRule> withStack = await loader.LoadSystemAsync(rulesPath, "Unity");

            Assert.Single(architectureOnly);
            Assert.Equal(2, withStack.Count);
            Assert.Contains(withStack, r => r.Name == "arch.mdc");
            Assert.Contains(withStack, r => r.Name == "unity.mdc");
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task LoadSystemRulesAsync_ThrowsWhenArchitectureFolderMissing()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            Directory.CreateDirectory(rulesPath);

            var loader = new RuleSetLoader(new MarkdownRuleRepository());

            await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
                loader.LoadSystemAsync(rulesPath));
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditFileAsync_ToolFailure_SkipsReportPersist()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string filePath = Path.Combine(targetsPath, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample { }");

            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("rule.mdc", "Use interfaces.")));
            AuditEngine engine = TestAudit.Engine(new FailingAiOrchestrator());

            string reportsPath = StorageLayout.ReportsDirectory(rulesPath);
            FileAuditResult result = await engine.AuditFileAsync(
                filePath,
                await loader.LoadAsync(rulesPath),
                reportsPath);

            Assert.Equal(AuditOutcome.Failed, result.Outcome);
            Assert.Equal(string.Empty, result.ReportPath);
            Assert.Equal("Local Engine Failure Unavailable", result.FailureReason);
            Assert.False(Directory.Exists(reportsPath));
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditFileAsync_GroundsFindingsAndWritesSummarySidecar()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string filePath = Path.Combine(targetsPath, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample\n{\n    public int Count { get; set; }\n}\n");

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

            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("rule.mdc", "Use interfaces.")));
            AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator(critique));

            FileAuditResult result = await engine.AuditFileAsync(
                filePath,
                await loader.LoadAsync(rulesPath),
                StorageLayout.ReportsDirectory(rulesPath));

            Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);

            string savedReport = await File.ReadAllTextAsync(result.ReportPath);
            Assert.Contains("## Grounding", savedReport);
            Assert.Contains("- F1 grounded - Sample.cs:3", savedReport);
            Assert.Contains("- F2 ungrounded - evidence not found in Sample.cs", savedReport);

            string summaryPath = AuditSummaryFormatter.GetSummaryPath(result.ReportPath);
            Assert.EndsWith("_Critique.summary.json", summaryPath);

            using var summary = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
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
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditFileAsync_TruncatedFindings_ReportsReviewRequiredAndFlagsSidecar()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string filePath = Path.Combine(targetsPath, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample { }\n");

            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("rule.mdc", "Use interfaces.")));
            AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT\n\n## Top Findings\n- [F1] Line: 1", truncated: true));

            FileAuditResult result = await engine.AuditFileAsync(
                filePath,
                await loader.LoadAsync(rulesPath),
                StorageLayout.ReportsDirectory(rulesPath));

            Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);
            Assert.Contains("Output limit reached", await File.ReadAllTextAsync(result.ReportPath));

            string summaryPath = AuditSummaryFormatter.GetSummaryPath(result.ReportPath);
            using var summary = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
            Assert.True(summary.RootElement.GetProperty("findingsTruncated").GetBoolean());
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditFileAsync_PreCheckFinding_HoldsRunAtReviewRequiredWhenModelPasses()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            string rulesPath = Path.Combine(workspace, "Rules");
            string targetsPath = Path.Combine(workspace, "Targets");
            Directory.CreateDirectory(rulesPath);
            Directory.CreateDirectory(targetsPath);

            string filePath = Path.Combine(targetsPath, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample\n{\n    // TODO: finish\n}\n");

            var loader = new RuleSetLoader(new FakeRuleRepository(new AuditRule("rule.mdc", "Use interfaces.")));
            AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT\nScore: 90\n\n## Top Findings\n- None\n"));

            FileAuditResult result = await engine.AuditFileAsync(
                filePath,
                await loader.LoadAsync(rulesPath),
                StorageLayout.ReportsDirectory(rulesPath));

            Assert.Equal(AuditOutcome.ReviewRequired, result.Outcome);

            string savedReport = await File.ReadAllTextAsync(result.ReportPath);
            Assert.Contains("## Pre-checks", savedReport);
            Assert.Contains("- P1 wip-marker - line 3", savedReport);
            Assert.Contains("Final status: REVIEW REQUIRED", savedReport);

            using var summary = System.Text.Json.JsonDocument.Parse(
                await File.ReadAllTextAsync(AuditSummaryFormatter.GetSummaryPath(result.ReportPath)));
            Assert.Equal("REVIEW REQUIRED", summary.RootElement.GetProperty("status").GetString());
            Assert.Equal("COMPLIANT", summary.RootElement.GetProperty("modelStatus").GetString());
            JsonElement preCheck = summary.RootElement.GetProperty("preChecks")[0];
            Assert.Equal("wip-marker", preCheck.GetProperty("check").GetString());
            Assert.Equal(3, preCheck.GetProperty("line").GetInt32());
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public async Task AuditFileAsync_TwiceWithinOneSecond_KeepsBothReports()
    {
        string workspace = CreateTempWorkspace();

        try
        {
            Directory.CreateDirectory(Path.Combine(workspace, "Rules"));
            string filePath = Path.Combine(workspace, "Sample.cs");
            await File.WriteAllTextAsync(filePath, "public class Sample { }");
            AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT"), new FixedTimeProvider());
            string reportsPath = StorageLayout.ReportsDirectory(Path.Combine(workspace, "Rules"));

            FileAuditResult first = await engine.AuditFileAsync(filePath, [], reportsPath);
            FileAuditResult second = await engine.AuditFileAsync(filePath, [], reportsPath);

            Assert.NotEqual(first.ReportPath, second.ReportPath);
            Assert.Equal(2, Directory.GetFiles(reportsPath, "*_Critique.md").Length);
            Assert.Equal(2, Directory.GetFiles(reportsPath, "*.summary.json").Length);
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    private static string CreateTempWorkspace()
    {
        return Path.Combine(Path.GetTempPath(), $"codesmell-engine-{Guid.NewGuid():N}");
    }

    private sealed class FakeRuleRepository : IRuleRepository
    {
        private readonly IReadOnlyList<AuditRule> _rules;

        public FakeRuleRepository(params AuditRule[] rules)
        {
            _rules = rules;
        }

        public bool FolderExists(string rulesFolderPath) => true;

        public Task<IEnumerable<AuditRule>> GetActiveRulesAsync(string rulesFolderPath)
        {
            return Task.FromResult<IEnumerable<AuditRule>>(_rules);
        }
    }

    private sealed class FakeAiOrchestrator : IAiOrchestrator
    {
        private readonly string _critique;
        private readonly bool _truncated;

        public FakeAiOrchestrator(string critique, bool truncated = false)
        {
            _critique = critique;
            _truncated = truncated;
        }

        public int LastSystemFileCount { get; private set; }

        public string? LastManifestText { get; private set; }

        public Task<AuditReport> AnalyzeCodeAsync(
            SourceFile file,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default)
        {
            onTokenReceived(_critique);
            return Task.FromResult(new AuditReport(file.FilePath, _critique, Truncated: _truncated));
        }

        public Task<AuditReport> AnalyzeSystemAsync(
            IReadOnlyList<SourceFile> files,
            string? manifestText,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default)
        {
            LastSystemFileCount = files.Count;
            LastManifestText = manifestText;
            onTokenReceived(_critique);
            return Task.FromResult(
                new AuditReport(SystemAuditIdentity.ReportBaseName, _critique));
        }
    }

    private sealed class FailingAiOrchestrator : IAiOrchestrator
    {
        public Task<AuditReport> AnalyzeCodeAsync(
            SourceFile file,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                AuditReport.ToolFailure(file.FilePath, "# Local Engine Failure\n\nUnavailable"));
        }

        public Task<AuditReport> AnalyzeSystemAsync(
            IReadOnlyList<SourceFile> files,
            string? manifestText,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                AuditReport.ToolFailure(SystemAuditIdentity.ReportBaseName, "# Local Engine Failure\n\nUnavailable"));
        }
    }
}
