# Pre-checks read Roslyn syntax trees

## Context

The deterministic pre-checks and the style fixers need to tell code apart from comments, string literals and disabled conditional blocks. A hand-written lexical scanner has to reimplement those parts of the C# grammar, including nested interpolated strings.

---

## Decision

`CodeSmellAuditor.Rules` parses each file with Roslyn and decides the checks from the syntax tree, without a workspace or compilation. The fixers use the same conventions.

---

## Consequences

- Literals, interpolations and comments are classified by the compiler's own parser.
- A pre-check and the fixer for the same rule share one predicate.
- Inactive conditional blocks need a second parse with the conditional symbols defined.
- The pre-checks depend on the Roslyn packages, and they see syntax only. Rules that need type information belong to the model.
