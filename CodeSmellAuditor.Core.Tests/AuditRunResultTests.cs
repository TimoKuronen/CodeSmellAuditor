using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public class AuditRunResultTests
{
    [Fact]
    public void ExitCode_AllPassed_IsZero()
    {
        var result = new AuditRunResult(new[]
        {
            new FileAuditResult("A.cs", "a.md", AuditOutcome.Passed),
            new FileAuditResult("B.cs", "b.md", AuditOutcome.Passed)
        });

        Assert.True(result.AllPassed);
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void ExitCode_ReviewRequired_IsOne()
    {
        var result = new AuditRunResult(new[]
        {
            new FileAuditResult("A.cs", "a.md", AuditOutcome.Passed),
            new FileAuditResult("B.cs", "b.md", AuditOutcome.ReviewRequired)
        });

        Assert.False(result.AllPassed);
        Assert.Equal(1, result.ExitCode);
    }

    [Fact]
    public void ExitCode_ToolFailure_IsTwo()
    {
        var result = new AuditRunResult(new[]
        {
            new FileAuditResult("A.cs", "a.md", AuditOutcome.Passed),
            new FileAuditResult("B.cs", "b.md", AuditOutcome.Failed)
        });

        Assert.False(result.AllPassed);
        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public void ExitCode_FailedDominatesReviewRequired()
    {
        var result = new AuditRunResult(new[]
        {
            new FileAuditResult("A.cs", "a.md", AuditOutcome.ReviewRequired),
            new FileAuditResult("B.cs", "b.md", AuditOutcome.Failed)
        });

        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public void ExitCode_EmptyRun_IsOne()
    {
        var result = new AuditRunResult(Array.Empty<FileAuditResult>());

        Assert.False(result.AllPassed);
        Assert.Equal(1, result.ExitCode);
    }
}
