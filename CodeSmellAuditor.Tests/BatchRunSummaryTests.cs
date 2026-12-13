using CodeSmellAuditor.Cli;
using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class BatchRunSummaryTests
{
    [Fact]
    public void Format_EmptyRun_ReportsZeroFiles()
    {
        string text = BatchRunSummary.Format(new AuditRunResult(Array.Empty<FileAuditResult>()));

        Assert.Equal("Batch summary: 0 files audited.", text);
    }

    [Fact]
    public void Format_MixedResults_ListsPassFailAndError()
    {
        var result = new AuditRunResult(new[]
        {
            new FileAuditResult("Good.cs", "g.md", AuditOutcome.Passed),
            new FileAuditResult("Bad.cs", "b.md", AuditOutcome.ReviewRequired),
            new FileAuditResult("Down.cs", string.Empty, AuditOutcome.Failed)
        });

        string text = BatchRunSummary.Format(result);

        Assert.Contains("Batch summary: 3 files - 1 passed, 1 review required, 1 failed", text);
        Assert.Contains("PASS  Good.cs", text);
        Assert.Contains("FAIL  Bad.cs", text);
        Assert.Contains("ERROR  Down.cs", text);
    }
}
