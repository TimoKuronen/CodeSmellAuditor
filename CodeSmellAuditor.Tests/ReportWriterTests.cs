using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class ReportWriterTests
{
    [Fact]
    public async Task AuditFileAsync_TwiceWithinOneSecond_KeepsBothReports()
    {
        using var workspace = new TempDirectory();

        string filePath = workspace.Write("Sample.cs", "public class Sample { }");
        AuditEngine engine = TestAudit.Engine(new FakeAiOrchestrator("Status: COMPLIANT"), new FixedTimeProvider());
        string reportsPath = StorageLayout.ReportsDirectory(workspace.File("Rules"));

        FileAuditResult first = await engine.AuditFileAsync(filePath, [], reportsPath);
        FileAuditResult second = await engine.AuditFileAsync(filePath, [], reportsPath);

        Assert.NotEqual(first.ReportPath, second.ReportPath);
        Assert.Equal(2, Directory.GetFiles(reportsPath, "*_Critique.md").Length);
        Assert.Equal(2, Directory.GetFiles(reportsPath, "*.summary.json").Length);
    }
}
