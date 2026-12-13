# Sample Report Format

This page shows the report of one audit of [SampleService.cs](../WorkstationStorage/Targets/SampleService.cs) with `qwen3.5:9b`.

## File naming

```text
{TargetFileNameWithoutExtension}_{yyyyMMdd_HHmmss}_Critique.md
{TargetFileNameWithoutExtension}_{yyyyMMdd_HHmmss}_Critique.summary.json
```

Example: `SampleService_20261213_061337_Critique.md`

System audits use a combined name: `SystemAudit_{yyyyMMdd_HHmmss}_Critique.md`.

## Front matter

```yaml
---
TargetFile: SampleService.cs
AuditDate: 2026-12-13 06:13:37
Tags: [code-smell-audit]
---
```

## Body (compact format)

```markdown
# Audit Report: SampleService.cs

Status: REVIEW REQUIRED
Score: 62

## Top Findings
- [F1] Line: 18 | Rule: 00-engineering-standard.mdc | Fix: judgment
  Evidence: `private static Dictionary<string, object> globalState = new();`
  Issue: Static mutable state in domain logic violates the rule against service locators and static globals.
- [F2] Line: 19 | Rule: 00-engineering-standard.mdc | Fix: judgment
  Evidence: `private List<string> recentActions = new();`
  Issue: Mutable instance state (`recentActions`) used for side effects without clear ownership or thread-safety guarantees.
- [F3] Line: 24 | Rule: 10-csharp-style.mdc | Fix: mechanical
  Evidence: `public interface ILogger { void Log(string msg); }`
  Issue: Interfaces defined in the same file as a concrete class violate the "one primary type per file" and project layout rules.
- [F4] Line: 25 | Rule: 10-csharp-style.mdc | Fix: mechanical
  Evidence: `public interface ICache { object Get(string key); void Set(string key, object val); }`
  Issue: Interfaces defined in the same file as a concrete class violate the "one primary type per file" and project layout rules.
- [F5] Line: 26 | Rule: 10-csharp-style.mdc | Fix: mechanical
  Evidence: `public interface IMetrics { void Increment(string name); }`
  Issue: Interfaces defined in the same file as a concrete class violate the "one primary type per file" and project layout rules.

## Missing Context
- Cannot verify if `ILogger`, `ICache`, etc. are defined in Infrastructure projects referenced by this Core assembly.
- Cannot determine if `globalState` is accessed from outside the class or thread-safe.

## Recommended Next Step
Move all interface definitions to separate files and remove static mutable fields from the domain service.

## Pre-checks

- P1 static-mutable-field - line 22: Static mutable field 'globalState' in non-static type 'SampleService'; this is shared global state.
- P2 constructor-too-large - line 25: Constructor of 'SampleService' takes 9 parameters; more than 5 suggests too many dependencies.
- P3 multiple-top-level-types - line 70: 7 top-level types in one file (SampleService, ILogger, ICache, IMetrics, IConfig, IAuthProvider, IDataStore); keep one primary type per file.

## Grounding

Model status: REVIEW REQUIRED | Final status: REVIEW REQUIRED | Grounded: 5 | Ungrounded: 0

- F1 grounded - SampleService.cs:22 (reported line 18, found at 22)
- F2 grounded - SampleService.cs:23 (reported line 19, found at 23)
- F3 grounded - SampleService.cs:70 (reported line 24, found at 70)
- F4 grounded - SampleService.cs:71 (reported line 25, found at 71)
- F5 grounded - SampleService.cs:72 (reported line 26, found at 72)
```

Everything above `## Pre-checks` is model output. For single-file audits the tool first appends `## Pre-checks`, exact findings decided from the source (the checks are listed under [Pre-checks](architecture.md#pre-checks)); any pre-check finding keeps the final status at review required even when the model reports compliant. The tool then appends `## Grounding` after checking each Evidence quote against the audited source: whitespace differences are ignored, `...` marks a gap within one line, and very short quotes are rejected. With a findings section, the final status is review required only when at least one finding is grounded; ungrounded findings never fail a run. Without a findings section, the model `Status:` line decides, and a missing or invalid Status fails closed.

Tool failures (Ollama down, empty response, budget exceeded) use exit `2`, print the cause, and do not write a critique file. `Score:` is a rough qualitative signal for that run only - not a regression metric.

## Summary sidecar

```json
{
  "contractVersion": 1,
  "target": "SampleService.cs",
  "report": "SampleService_20261213_061337_Critique.md",
  "modelStatus": "REVIEW REQUIRED",
  "status": "REVIEW REQUIRED",
  "findingsSectionFound": true,
  "findingsTruncated": false,
  "grounded": 5,
  "ungrounded": 0,
  "findings": [
    {
      "id": "F1",
      "file": "SampleService.cs",
      "line": 22,
      "rule": "00-engineering-standard.mdc",
      "fix": "judgment",
      "grounded": true,
      "issue": "Static mutable state in domain logic violates the rule against service locators and static globals.",
      "evidence": "private static Dictionary<string, object> globalState = new();",
      "note": "reported line 18, found at 22"
    }
  ],
  "usage": {
    "promptTokens": 1763,
    "outputTokens": 445,
    "promptChars": 7916,
    "numCtx": 8192,
    "charsPerToken": 4.49,
    "contextHeadroomTokens": 5984
  },
  "preChecks": [
    {
      "id": "P1",
      "check": "static-mutable-field",
      "line": 22,
      "message": "Static mutable field 'globalState' in non-static type 'SampleService'; this is shared global state.",
      "evidence": "private static Dictionary<string, object> globalState = new();"
    },
    {
      "id": "P2",
      "check": "constructor-too-large",
      "line": 25,
      "message": "Constructor of 'SampleService' takes 9 parameters; more than 5 suggests too many dependencies.",
      "evidence": "public SampleService("
    }
  ]
}
```

The excerpt lists one finding and two pre-check hits; the sidecar holds every finding, grounded or not, and every hit. `usage` carries the token counts Ollama reports for the call and is absent when Ollama does not report them.

## Interrupted reports

If the model reaches its output limit before the findings end, the report is kept with the findings it has, `findingsTruncated` is `true`, and the final status is review required. A cut in a later section does not affect the status.
