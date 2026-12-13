# Command line flags win over environment variables

## Context

Storage path and model can come from a flag or from an environment variable. An environment variable persists across runs and is easy to forget, while a flag states what one run is meant to do.

---

## Decision

`AppConfiguration.Resolve` takes the caller's value first, then the environment variable, then the built-in default.

---

## Consequences

- One run can override a machine-wide setting without changing it.
- The context limits have no flags and come from environment variables or defaults.
- The evaluation runner pins its model and reads neither, so the benchmark series is not changed by the machine's settings.
