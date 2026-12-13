# Local model only

## Context

An audit sends whole source files and the rule packs to a model. A hosted model receives that source on another party's machine and bills for each run.

---

## Decision

Audits call a model served by Ollama on the same machine. `IAiOrchestrator` is the seam between the engine and the model, and `OllamaAiOrchestrator` is its implementation.

---

## Consequences

- Source stays on the machine, and a run needs no API key and costs nothing per call.
- The model, its context window and its output budget are sized to local hardware, so prompts have a character budget and rule packs are compact.
- Model output is treated as unreliable: rules that need no judgment are decided in code, and model findings are checked against the source.
- Tests and CI use fakes in place of Ollama.
