# CodeSmellAuditor

Local-first C# code review CLI. It audits files and related file sets against markdown rule packs via [Ollama](https://ollama.com/), streams the critique live, and writes timestamped markdown reports.

Rules that need no judgment are decided in code: deterministic pre-checks run beside the model, and Roslyn fixers rewrite mechanical style violations. Model findings count only when the code they quote is found in the audited source.

[![CI](https://github.com/TimoKuronen/CodeSmellAuditor/actions/workflows/ci.yml/badge.svg)](https://github.com/TimoKuronen/CodeSmellAuditor/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

## Highlights

- Single-file and multi-path `sniff` against local markdown rule packs (`.mdc`); batch mode via `WorkstationStorage/Targets/`
- Opt-in stack packs via `--stack` (e.g. `Unity` under `Rules/Stacks/Unity/`); default packs stay stack-agnostic
- `sniff-system` for two or more related files (optional `--manifest`) using `Rules/Architecture/` and one combined report
- Local Ollama only — source stays on your machine
- Streaming console output with Spectre Status until first token; timestamped reports under `WorkstationStorage/Reports/`
- Grounded findings: each finding quotes the source, the quote is verified against the audited files, and pass/fail counts verified model findings only (exit `0`/`1`); a report cut off before its findings end cannot pass; tool/wiring failures exit `2` with the cause printed and skip report persistence; `Score` is informational only
- Deterministic pre-checks on every single-file audit, independent of the model: one primary type per file, file name matching the type, unresolved WIP markers and stubs, commented-out code blocks, static mutable fields, private field naming, constructor size, enum-only files, empty catch blocks, service locator access, and non-ASCII comments; the Unity stack adds Unity lookup calls and region names; any hit holds the run at review required
- `fix` rewrites files for mechanical style rules without a model (private field naming through Roslyn rename, region removal, commented-out code removal), shows a diff, writes all changes or a file-by-file selection after confirmation, and keeps the original encoding and line endings; every result is checked to compile with the same number of errors and to be idempotent
- Compact `*.summary.json` sidecar next to each report (status, grounded/ungrounded counts, one entry per finding, token usage) for scripts and tooling
- Evaluation project that audits fixed fixtures against answer keys and records hits, noise, timing, and token use per run in a results table with a comparison to the previous run
- Layered Core, Infrastructure, Rules, Fix, Cli, and Eval projects with interfaces for rule loading, AI orchestration, file access, report writing, and style fixers
- xUnit tests with fakes and output snapshots (no Ollama in CI); GitHub Actions on Ubuntu builds with warnings as errors and checks formatting

## Architecture

```text
Cli   CliApplication (composition root: AppConfiguration + HttpClient)
        -> CliAuditHost (batch + sniff + sniff-system) -> AuditEngine
        -> CliFixHost -> FixEngine (Roslyn fixers)
Core  AuditEngine, RuleSetLoader
        -> pre-checks, grounding, report formatting
Infrastructure
        -> MarkdownRuleRepository, source files, ReportWriter
        -> OllamaAiOrchestrator -> OllamaChatClient
Eval  EvalRunner -> AuditEngine over fixed fixtures
```

Details: [docs/architecture.md](docs/architecture.md)

## Stack

- C# / .NET 10
- [Ollama](https://ollama.com/) local HTTP API
- [Spectre.Console](https://spectreconsole.net/) (Status + streaming)
- Roslyn (pre-checks and style fixers)
- xUnit
- Markdown rule packs (`.mdc`)

## Docs

- [Architecture](docs/architecture.md)
- [Decision records](docs/decisions/)
- [Sample report excerpt](docs/sample-report-excerpt.md)

## License

[MIT](LICENSE)
