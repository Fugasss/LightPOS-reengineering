# ADR 005: Vendor ModernUIDoneRight as source

## Context

Upstream LightPOS referenced `ModernUIDoneRight.dll` by a path outside the repository, so a clean clone could not build. The library is MIT-licensed, by the same author, and has had no commits since 2020.

## Options

1. Vendor the source into `external/`.
2. A Git submodule.
3. Replace it with another control library.

## Decision

Vendored at commit `29ee8f1` (the last before the final LightPOS commit) into `external/ModernUIDoneRight/`, with its licence and `SOURCE.md`. Every change to it is a separate commit.

## Consequences

- The library is retargeted and fixed in place (4.8 in phase 0, .NET 10 in phase 2.6).
- A submodule would still need a fork to carry those changes; replacing the library would change every form.
