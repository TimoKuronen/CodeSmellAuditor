# Findings are grounded in code

## Context

Small local models report findings about code that is not in the file, and cite wrong line numbers. A verdict taken from the report text alone repeats those errors.

---

## Decision

Every finding quotes one line of source. `FindingGroundingValidator` looks for that quote in the audited files, ignoring whitespace differences, and records the line where it is found. The final status counts grounded findings only. A second model pass as a checker is the alternative; it costs another call and can be wrong in the same way.

---

## Consequences

- An invented finding never fails a run.
- The check is deterministic, costs no model calls and is covered by unit tests.
- A true finding with a paraphrased quote is counted as ungrounded. The report lists it with the reason.
- Grounding shows that the quoted code exists, not that the judgment about it is correct.
