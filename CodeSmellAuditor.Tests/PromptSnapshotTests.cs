using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class PromptSnapshotTests
{
    private static readonly AuditRule[] Rules =
    [
        new("first.mdc", "Prefer interfaces at boundaries."),
        new("second.mdc", "One primary type per file.")
    ];

    private static readonly SourceFile[] Files =
    [
        new("/proj/Core.cs", "public class Core { }"),
        new("/proj/Ui.cs", "public class Ui { }")
    ];

    [Fact]
    public void FileAudit_SystemPrompt() =>
        Snapshot.Matches("file-audit-system-prompt", AuditPromptBuilder.BuildSystemPrompt(Rules));

    [Fact]
    public void FileAudit_UserPrompt() =>
        Snapshot.Matches("file-audit-user-prompt", AuditPromptBuilder.BuildUserPrompt(Files[0]));

    [Fact]
    public void SystemAudit_SystemPrompt() =>
        Snapshot.Matches("system-audit-system-prompt", SystemAuditPromptBuilder.BuildSystemPrompt(Rules));

    [Theory]
    [InlineData("system-audit-user-prompt-with-manifest", "Core loads before Ui.")]
    [InlineData("system-audit-user-prompt-without-manifest", null)]
    public void SystemAudit_UserPrompt(string snapshot, string? manifest) =>
        Snapshot.Matches(snapshot, SystemAuditPromptBuilder.BuildUserPrompt(Files, manifest));
}
