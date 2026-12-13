# No dependency injection container

## Context

The hosts build a handful of objects once per run, and the choice between them depends on parsed command line values such as the command and the model.

---

## Decision

`CliApplication` constructs the object graph with constructor calls. The evaluation runner composes its own. Classes take their dependencies through constructors and interfaces.

---

## Consequences

- The whole graph is readable in one method, and a missing dependency is a compile error.
- Core and Infrastructure carry no container package.
- A new dependency of the engine is added in each composition root.
