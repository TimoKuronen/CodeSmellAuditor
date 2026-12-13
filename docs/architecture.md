# Architecture

## Overview

CodeSmellAuditor follows a simple layered design with explicit interfaces so the audit engine stays independent of rule storage format and AI provider. Cli owns interactive presentation; Core owns the domain types, prompts, the audit pipeline and the interfaces it needs; Infrastructure implements them over Ollama and the file system and resolves configuration; Rules owns the syntax-tree pre-checks and the conventions they share with the fixers; Fix owns the model-free style fixes; Eval scores audits against fixed answer keys.

```mermaid
flowchart TB
    subgraph cli [CodeSmellAuditor.Cli]
        Program[CliApplication composition root]
        Host[CliAuditHost]
        FixHost[CliFixHost]
    end

    subgraph core [CodeSmellAuditor.Core]
        Engine[AuditEngine]
        Loader[RuleSetLoader]
        Rules[IRuleRepository]
        AI[IAiOrchestrator]
        Sources[ISourceFileStore]
        Writer[IReportWriter]
        PromptBuilder[AuditPromptBuilder]
        PreChecks[SourcePreChecks]
    end

    subgraph infrastructure [CodeSmellAuditor.Infrastructure]
        Config[AppConfiguration]
        Repository[MarkdownRuleRepository]
        Orchestrator[OllamaAiOrchestrator]
        Chat[OllamaChatClient]
        Files[FileSystemSourceFiles]
        Reports[ReportWriter]
    end

    subgraph rulesProject [CodeSmellAuditor.Rules]
        Checker[SourceChecker]
        Conventions[Field, region and commented-code conventions]
    end

    subgraph fix [CodeSmellAuditor.Fix]
        FixEngine[FixEngine]
        Fixers[IStyleFixer]
        Applier[FixApplier]
    end

    subgraph eval [CodeSmellAuditor.Eval]
        Runner[EvalRunner]
    end

    subgraph storage [WorkstationStorage]
        RulesFolder[Rules/]
        TargetsFolder[Targets/]
        ReportsFolder[Reports/]
    end

    subgraph external [External]
        Ollama[Ollama localhost:11434]
    end

    Program --> Host
    Program --> Engine
    Program --> Config
    Program --> FixHost
    Host --> Engine
    Host --> Loader
    Host --> Sources
    Loader --> Rules
    Engine --> AI
    Engine --> Sources
    Engine --> Writer
    Engine --> PreChecks
    Repository -.implements.-> Rules
    Orchestrator -.implements.-> AI
    Files -.implements.-> Sources
    Reports -.implements.-> Writer
    Orchestrator --> PromptBuilder
    Orchestrator --> Chat
    PreChecks --> Checker
    Fixers --> Conventions
    FixHost --> FixEngine
    FixHost --> Applier
    FixEngine --> Fixers
    Runner --> Engine
    Repository --> RulesFolder
    Files --> TargetsFolder
    Reports --> ReportsFolder
    Chat --> Ollama
```

## Projects

| Project | Responsibility |
|---------|---------------|
| CodeSmellAuditor.Cli | `CliApplication` (argument parsing, storage checks, composition, exit codes), `CliAuditHost` audit UX (Spectre Status + streaming), `CliFixHost` fix UX |
| CodeSmellAuditor.Core | `AuditEngine` audit pipeline, `RuleSetLoader`, domain types, interfaces, prompt builders and budgeting, finding grounding, report formatting |
| CodeSmellAuditor.Infrastructure | `OllamaAiOrchestrator` and `OllamaChatClient`, `MarkdownRuleRepository`, source file access, `ReportWriter`, application configuration |
| CodeSmellAuditor.Rules | `SourceChecker` pre-checks on a Roslyn syntax tree, check names, and the field naming, region and commented-code conventions shared with the fixers |
| CodeSmellAuditor.Fix | Roslyn-based style fixers, `FixEngine` planning and validation, `FixApplier` file writes, line diff |
| CodeSmellAuditor.Eval | Benchmark runner, answer-key scoring, results table |
| CodeSmellAuditor.Tests | xUnit tests for Core, Infrastructure, the Rules pre-checks, Cli argument parsing and exit codes, Fix, and Eval, using fakes in place of Ollama; approved snapshots pin the prompts, reports, sidecars, and pre-check findings |

## Key types

### IRuleRepository

Loads active governance rules from a folder. `MarkdownRuleRepository` reads `.mdc` audit packs by default; reference `.md` manuals are excluded from runtime prompts. Compact excerpts keep prompts within local model context; report shape is owned by `AuditPromptBuilder`. Root `Rules/*.mdc` are stack-agnostic. Opt-in stack packs live under `Rules/Stacks/<name>/` (loaded only when `--stack` is set). Architecture packs under `Rules/Architecture/` are used by sniff-system.

### IAiOrchestrator

Sends source code and rules to an AI backend and returns an `AuditReport`: the reply, whether the output was truncated, and token usage, or a failure with its cause. The report carries no verdict; `AuditEngine` decides the `AuditOutcome` (`Passed`, `ReviewRequired`, or `Failed`) after grounding. Supports single-file `AnalyzeCodeAsync` and multi-file `AnalyzeSystemAsync`. `OllamaAiOrchestrator` builds the prompts, streams tokens through an injected `OllamaChatClient`, and uses bounded output templates. Transport, empty-response, and budget failures come back as failed reports and are not persisted as critiques. Both methods accept a `CancellationToken`; a cancelled audit throws `OperationCanceledException` and writes no report.

### OllamaChatClient

Calls Ollama `/api/chat` over an injected `HttpClient` (bound at the composition root) with thinking disabled. It streams the reply and returns the content, the error text Ollama reports, whether the output limit ended the reply (`done_reason`), and the token counts. HTTP failures surface as exceptions.

### AppConfiguration

Resolves the storage path, audit model, context limits, and stack for a host. Caller-supplied values win over environment variables. The storage path defaults to the nearest `WorkstationStorage` folder above the executable.

### AuditPromptBuilder

Assembles system instructions, rule excerpts, and source text. Enforces a character budget before calling Ollama.

### AuditEngine

Presentation-neutral domain API:

1. `AuditFileAsync` - analyze one file, optional token callback, ground the findings, hand the report and summary sidecar to `IReportWriter` when outcome is not `Failed`
2. `AuditSystemAsync` - analyze two or more files as one architecture audit (optional manifest text)

### RuleSetLoader

`LoadAsync` loads the compact rules of a folder; an optional stack name concatenates `Rules/Stacks/<name>/`. `LoadSystemAsync` loads the Architecture packs plus optional stack packs for sniff-system. `StorageLayout` holds the path rules for those folders and for the reports folder.

### ReportWriter

Writes the markdown report and its sidecar, creating the reports folder when needed. The time comes from an injected `TimeProvider`. A report never replaces an earlier one: a second audit of the same name within one second gets a counter after the timestamp.

### SystemAuditPromptBuilder

Assembles architecture-mode system/user prompts (manifest + multi-file sources) with a larger character budget via `AuditConfiguration.ForSystemAudit`. Single-file prompts stay in `AuditPromptBuilder`.

### Finding grounding

`AuditFindingParser` reads structured findings (Id, File, Line, Rule, Fix, Evidence, Issue) from `## Top Findings` or `## Cross-File Findings`, tolerating layout drift from small models. `FindingGroundingValidator` checks each Evidence quote against the audited source (whitespace-insensitive; `...` marks a gap within one line; quotes under 12 characters are rejected) and records the verified line. `AuditGrounding` turns the model Status plus grounded findings into the final `AuditOutcome`. `AuditSummaryFormatter` appends a `## Grounding` section to the report and writes the JSON sidecar. Grounding happens in `AuditEngine`, so `IAiOrchestrator` implementations stay unaware of it.

### Pre-checks

`SourceChecker` in `CodeSmellAuditor.Rules` decides, from the syntax tree alone, the rules that need no judgment; `SourcePreChecks` in Core numbers its hits (`P1`, `P2`, ...):

| Check | Fires on |
|-------|----------|
| `multiple-top-level-types`, `file-name-mismatch` | More than one top-level type per file; a file name that differs from its only type |
| `wip-marker` | Unresolved `TODO`/`FIXME`/`HACK`/`TEMP`/`WIP` comments, `#if false` blocks, `NotImplementedException` stubs |
| `commented-out-code` | Runs of two or more commented-out code lines |
| `static-mutable-field` | A `static` field that is neither `readonly` nor `const` in a non-static type |
| `private-field-naming` | A private instance field that starts uppercase or with `m_`, `s_`, `k_` (`_camelCase` is accepted) |
| `constructor-too-large` | More than five constructor parameters on a class or struct, primary constructors included; positional records are exempt |
| `enum-only-file` | A file whose only top-level type is a non-public enum |
| `empty-catch` | A `catch` block with no statements, whether or not it holds a comment |
| `hidden-dependency-lookup` | `ServiceLocator.` access; with the Unity stack also `FindObjectOfType` and its variants, `GameObject.Find`, `Resources.Load` |
| `non-ascii-comment` | Comment text with non-ASCII characters (one finding per file with the line count) |
| `region-block` | With the Unity stack, `#region` names outside Serialized Fields, Lifecycle, Public API, Private Helpers (one finding per file) |

The checks read a Roslyn syntax tree (syntax only, no workspace or compilation), so string and char literals, nested interpolations and comments are classified by the parser. Comment text and code presence are collected per line from the trivia. Code in an inactive conditional block is only text to the parser, so a second tree is parsed with every symbol named in a conditional directive defined; each block is then live in at least one tree and findings from both trees are merged. A line that is live in neither tree (for example the body of `#if false`) contributes no comment text. Delegates are not counted as types. `AuditEngine` runs the checks for single-file audits with the active stack name, appends a `## Pre-checks` section, and writes the findings to the sidecar. Any finding holds the final status at review required even when the model reports compliant. System audits do not run them.

### Style fixes

`CodeSmellAuditor.Fix` rewrites files for rules that can be fixed mechanically, without a model. Each rule has one `IStyleFixer` that is deterministic and idempotent and reports its edits (`FixChange`) and the violations it left alone (`FixSkip`, with the reason). `PrivateFieldNamingFixer` renames private instance fields that are not camelCase through Roslyn's symbol rename, so every reference in the file follows and name conflicts are qualified. It skips fields that carry attributes other than a small neutral set (the name may be a serialization contract), fields of partial types, names that would be keywords, and names that already exist in the type. It uses the same predicate as the `private-field-naming` pre-check. `RegionFixer` removes `#region` and `#endregion` lines whose name is not one of the fixed structural names (Serialized Fields, Lifecycle, Public API, Private Helpers), found through the syntax tree so text in strings and comments is never touched; the code between the directives is unchanged, and a region without a matching `#endregion` is skipped. `CommentedOutCodeFixer` removes the lines of each run the `commented-out-code` pre-check describes (two or more comment-only lines that read as code) and leaves at most one blank line where a run was. It skips runs inside `#if` blocks, runs that are part of a block comment, and runs next to an XML documentation comment. `FieldNameConvention`, `RegionConvention` and `CommentedCodeConvention` live in `CodeSmellAuditor.Rules` and are the same predicates the pre-checks use. `RegionFixer` and `CommentedOutCodeFixer` rebuild the text through one line-removal helper.

`FixEngine` accepts a fixer result only when the file compiles with the same number of errors as before and a second run of the fixer changes nothing; a rejected result is dropped and reported, while the results accepted from other fixers are kept. A file whose bytes do not survive a decode and encode round trip, such as a legacy code page without a byte order mark, is reported and never written. The compilation uses the .NET runtime references only, so types from other assemblies stay unresolved on both sides of the comparison. `FixApplier` writes a file only if its hash still matches the one read when planning, keeps the original encoding, BOM and line endings, and writes a `.bak` copy when the file is not inside a git checkout. `LineDiff` produces the changed lines with context for the preview.

### CliAuditHost

Audits the files of a batch or sniff run through one shared loop. Each audit call, single-file or system, sends its tokens through a channel: the Spectre spinner runs until the first token arrives and is gone before the reply is streamed, and the saved report path follows.

### CliFixHost

Expands the `fix` paths through `SourceFileEnumerator` (folders are scanned recursively, skipping build, package, and IDE folders and generated files), plans with `FixEngine`, and prints the diff, the skipped violations, and the rejected files. It offers to apply all changes, review file by file, or cancel, and writes the chosen files through `FixApplier`. A file that cannot be written is reported as not written and the remaining files are still written.

## Design decisions

| Decision | Rationale |
|----------|-----------|
| Interfaces for rules and AI | Swap the rule source or AI backend without changing the engine; tests use fakes |
| Cli owns the spinner and streaming | Presentation stays out of Core; a channel separates receiving tokens from printing them, so the spinner never redraws over the reply |
| File-level Core API | Keeps Core modular; Cli drives one or more files via sniff while Core stays per-file; sniff-system is an explicit multi-file sibling API |
| Streaming token callback | Immediate feedback without Core knowing about the console |
| Compact `.mdc` rules at runtime | Keeps prompt size within local model context |
| Architecture rules under `Rules/Architecture/` | System audits do not inflate single-file prompts |
| Stack packs under `Rules/Stacks/<name>/` | Stacks such as Unity are opt-in via `--stack`; default packs stay stack-agnostic |
| Bounded report template | Prevents reasoning models from consuming output budget |
| Fail-closed verdicts | A missing or invalid `Status:` line, or findings cut off by the output limit, never pass |
| Exact rules in code, not in the model | Rules decidable from the source alone (see Pre-checks) are checked deterministically, so a small model cannot miss them and they cost no model calls |
| Grounding in code, not in the model | Small local models invent or misplace findings; verifying quotes against the source is exact and costs no model calls |
| Score is informational | Model-emitted qualitative signal; not used for exit codes or regression |
| Env vars for storage, model, and context config | Portable across machines; `CODESMELL_NUM_CTX` and `CODESMELL_NUM_PREDICT` apply to batch and sniff, while sniff-system uses its fixed larger budget |

Decision records: [local model only](decisions/0001-local-model-only.md), [grounding in code](decisions/0002-grounding-in-code.md), [Roslyn syntax trees](decisions/0003-roslyn-syntax-trees.md), [no DI container](decisions/0004-no-di-container.md), [fail-closed verdicts](decisions/0005-fail-closed-verdicts.md), [flags over environment variables](decisions/0006-flags-over-environment.md).

## Dependency direction

```
Cli  -> Core -> Rules -> (Roslyn syntax)
Cli  -> Infrastructure -> Core
Cli  -> Infrastructure -> (filesystem, HttpClient)
Cli  -> Fix  -> Rules
Cli  -> Fix  -> (Roslyn, filesystem)
Eval -> Infrastructure -> Core
```

Core does not reference Cli or Fix; Fix does not reference Core; Rules references neither. Core does not reference Infrastructure. AI calls, rule loading, source files and report writing are behind interfaces.

## CLI entry points

| Mode | Invocation | Source | Exit behavior |
|------|------------|--------|---------------|
| Batch | no args | `WorkstationStorage/Targets/*.cs` | Summary; exit `0`/`1`/`2`; Enter-to-exit unless `--non-interactive` |
| Sniff | `sniff path\to\File.cs [more.cs...]` | one or more external paths in place | no Enter wait; exit `0`/`1`/`2` from aggregate outcome |
| Sniff-system | `sniff-system path\to\A.cs path\to\B.cs [...]` | two or more external paths; optional `--manifest` | one combined architecture report; no Enter wait; exit `0`/`1`/`2` |
| Fix | `fix path\to\Folder-or-File.cs [...]` | files and folders, scanned recursively; no rules folder or Ollama needed | diff preview, then apply all, review file by file, or cancel; `--yes` writes without asking, `--dry-run` never writes, `--non-interactive` writes only with `--yes` |

### Shared options

| Flag | Purpose | Environment fallback |
|------|---------|----------------------|
| `--model <name>` | Ollama model for this run | `CODESMELL_MODEL` |
| `--storage <path>` | WorkstationStorage root | `CODESMELL_STORAGE` |
| `--stack <name>` | Opt-in stack pack under `Rules/Stacks/<name>/` (e.g. `Unity`) | — |
| `--manifest <path>` | Free-text architecture contract (sniff-system only) | — |
| `--non-interactive` | Skip batch Enter wait | — |

Flags may appear before or after `sniff` / `sniff-system`.

Batch and sniff reuse `CliAuditHost` Status wrapping and `AuditEngine.AuditFileAsync` with root `Rules/*.mdc`. Optional `--stack` concatenates `Rules/Stacks/<name>/*.mdc` onto that set. Sniff-system uses `RuleSetLoader.LoadSystemAsync` (Architecture packs plus optional stack packs), `AuditSystemAsync` / `AnalyzeSystemAsync` with a larger `AuditConfiguration.ForSystemAudit` budget, and writes one `SystemAudit_*_Critique.md` report when the outcome is not `Failed`. Rules and reports always come from auditor storage; sniff modes never copy into Targets. Empty batch runs (no `*.cs` targets) exit `1`. Argument, wiring, and missing-path errors at the CLI exit `2`. Multi-path sniff loads rules once and audits files sequentially. `scripts/sniff.ps1` forwards `-Target` paths plus optional `-Model` / `-Storage` / `-Stack`; `-System` and `-Manifest` map to `sniff-system`.

### Report contract

| Field | Role |
|-------|------|
| `Status:` | Model verdict (`COMPLIANT` or `REVIEW REQUIRED`). Missing or invalid fails closed to review required. |
| Findings | `## Top Findings` (single file) or `## Cross-File Findings` (system): `[F1] File: \| Line: \| Rule: \| Fix: mechanical\|judgment`, then `Evidence:` (one source line, verbatim) and `Issue:`. `- None` when there are none. |
| Final status | With a findings section: review required when at least one finding is grounded, compliant when none are, regardless of the model Status. Without one: the model Status decides. Review required whenever the output limit cut the report before the findings ended. Maps to exit `0` or `1`. |
| `## Pre-checks` | Appended by the tool for single-file audits: exact findings (`P1`, `P2`, ...) with check name, line, and message, or `None.`. Any finding keeps the final status at review required. |
| `## Grounding` | Appended by the tool: model vs final status, counts, and per-finding grounded / ungrounded with verified `file:line` or the reason. |
| `*_Critique.summary.json` | Sidecar with `contractVersion`, `target`, `report`, `modelStatus`, `status`, `findingsSectionFound`, `findingsTruncated`, `grounded`, `ungrounded`, and `findings` (`id`, `file`, `line`, `rule`, `fix`, `grounded`, `issue`, `evidence`, `note`), and `usage` when Ollama reports token counts (`promptTokens`, `outputTokens`, `promptChars`, `numCtx`, `charsPerToken`, `contextHeadroomTokens`), and `preChecks` for single-file audits (`id`, `check`, `line`, `message`, `evidence`). |
| Tool failure | Ollama unreachable, empty response, budget exceeded, or CLI wiring errors. Maps to `AuditOutcome.Failed` / exit `2`; no critique file written; the cause is printed. |
| `Score:` | Rough qualitative signal for that run only. Model-emitted, non-deterministic; not a regression metric. Status and Top Findings carry the verdict; Score differences between runs are not comparable. |

### Exit codes

| Code | Meaning |
|------|---------|
| `0` | Every audited target passed (final status `COMPLIANT`) |
| `1` | At least one final `REVIEW REQUIRED`, or empty batch (nothing to pass); no tool failures |
| `2` | At least one tool/wiring failure (`Failed`), or CLI could not start the audit (invalid arguments, missing Rules/Targets, bad paths, missing stack folder) |

Ctrl+C cancels any command with exit code `130`; the interrupted audit writes no report.

`fix` exit codes: `0` when nothing is pending or everything planned was written, `1` when planned changes were not written (dry run, declined, or a file changed after planning), `2` when a fix was rejected or a path was invalid.

## Evaluation

`CodeSmellAuditor.Eval` scores the audit output against fixed answer keys. `eval/fixtures/` holds five C# fixtures, each with a `*.key.json`: planted rule-shaped issues, planted judgment-level defects, a clean control that must come back `COMPLIANT`, a file near the input character budget, and a Unity file audited with `--stack Unity`. A key item has an id, a kind (`blatant` or `judgment`), a line range, text patterns, and optionally the pre-check that can satisfy it.

Each fixture is audited through `AuditEngine` and read back from its summary sidecar. A grounded finding hits an item when its evidence line lies within the item's range (plus a two-line tolerance, with the line re-derived from where the evidence appears in the source) and its text matches a pattern; each finding satisfies at most one item. Grounded findings that satisfy none are noise, and any finding on the clean control is a false positive. Pre-check hits are counted separately from model hits.

A run repeats the corpus several times and records the mean and min-max spread per metric as one row of an append-only CSV, with the git sha and content hashes of the corpus, prompt, rule packs, and the Core, Rules, and Infrastructure sources. A regenerated markdown table compares each row with the previous row of the same model and marks changes inside the repeat spread. The results and raw reports live under `eval/results/`, outside version control. The token cost of reading the output is estimated from text size in three variants: the report, the sidecar alone, and the report with the source.
