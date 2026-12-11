using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public class AuditReportParserTests
{
    private static bool Passes(string reportBody) =>
        AuditReportParser.ParseStatusValue(reportBody) == AuditReportParser.CompliantStatus;

    [Theory]
    [InlineData("Status: COMPLIANT", true)]
    [InlineData("Status: REVIEW REQUIRED", false)]
    [InlineData("# Report\nStatus: COMPLIANT\nScore: 90", true)]
    [InlineData("# Report\nStatus: REVIEW REQUIRED\nScore: 40", false)]
    [InlineData("status: compliant", true)]
    [InlineData("Status: Review Required", false)]
    public void ParseStatusValue_ReadsExactStatusLine(string body, bool expectedPass)
    {
        Assert.Equal(expectedPass, Passes(body));
    }

    [Fact]
    public void ParseStatusValue_MissingStatusLine_FailsClosed()
    {
        Assert.False(Passes("Some text with REVIEW REQUIRED in it"));
        Assert.False(Passes("All checks passed."));
        Assert.False(Passes("This report looks COMPLIANT overall."));
    }

    [Fact]
    public void ParseStatusValue_EmptyOrWhitespace_FailsClosed()
    {
        Assert.False(Passes(""));
        Assert.False(Passes("   \n\t  "));
        Assert.False(Passes(null!));
    }

    [Fact]
    public void ParseStatusValue_UnknownStatusValue_FailsClosed()
    {
        Assert.False(Passes("Status: PASS"));
        Assert.False(Passes("Status: COMPLIANT WITH NOTES"));
        Assert.False(Passes("Status:"));
    }

    [Fact]
    public void ParseStatusValue_TruncatedReportWithoutStatus_FailsClosed()
    {
        string truncated = """
            # Audit Report: SampleService.cs

            ## Top Findings
            - Domain logic references UI directly
            """;

        Assert.False(Passes(truncated));
    }
}
