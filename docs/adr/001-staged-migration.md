# ADR 001: Staged migration

## Context

LightPOS is about 5100 lines of hand-written code (`docs/evidence/baseline/summary.md`) with no tests at the baseline. No sale can be completed (F1, F2, F9), and the code mixes UI, rules and data access (A1, A2). The deadline is short (`docs/governance.md`).

## Options

1. Stay on .NET Framework 4.8 and fix defects in place.
2. Rewrite from scratch on a modern stack.
3. Staged migration: pin the behaviour with tests, upgrade the platform in place, then move rules and data access behind interfaces one part at a time.

## Decision

Option 3. Each phase leaves a building, starting application.

## Consequences

- Characterisation tests come first (phase 1); they show every intended change of behaviour.
- The legacy and the new code coexist for a while (adapters in phase 3, both data layers until phase 4.6).
- Option 1 would keep an end-of-life platform and the vulnerable packages that only have fixes for newer targets. Option 2 would throw away the only working parts (forms, UI library) and gives no safety net.
