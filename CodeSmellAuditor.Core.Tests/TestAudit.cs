using CodeSmellAuditor.Core;
using CodeSmellAuditor.Infrastructure;

namespace CodeSmellAuditor.Core.Tests;

/// <summary>
/// An audit engine wired to the real file system with a caller-supplied model.
/// </summary>
internal static class TestAudit
{
    public static AuditEngine Engine(IAiOrchestrator orchestrator, TimeProvider? timeProvider = null) =>
        new(orchestrator, new FileSystemSourceFiles(), new ReportWriter(timeProvider ?? TimeProvider.System));
}
