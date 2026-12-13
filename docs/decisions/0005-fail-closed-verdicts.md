# Verdicts fail closed

## Context

Model output drifts: the status line can be missing or malformed, and the output limit can cut a report short. The exit code is meant to be usable by scripts.

---

## Decision

A run passes only on positive evidence. A missing or invalid `Status:` line, or a report cut off before its findings end, gives review required. A pre-check finding gives review required whatever the model says. A tool failure is a separate outcome with exit code `2`, and it writes no report.

---

## Consequences

- Exit code `0` means every target was audited and passed.
- A compliant file can be held at review required by a badly formed reply, and needs another run.
- An empty batch exits `1`, since nothing passed.
