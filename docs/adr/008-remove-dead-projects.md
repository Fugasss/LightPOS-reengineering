# ADR 008: Remove dead projects and classes

## Context

`LightBankBackend` is referenced by no project and does not compile (CS1705, phase 0). `MioReaderWrapper` (a card reader wrapper) and `Money` are never used. The settings manager finds no setting holder, because the only holder class does not implement the interface, so it loads and saves nothing (A6, `docs/evidence/phase1/code-searches.txt`).

## Options

1. Keep and port them.
2. Remove them; they stay available at the tag `v0-legacy-baseline`.

## Decision

Remove them in phase 2.3.

## Consequences

- Newtonsoft.Json was used only by the settings manager and goes with it, which removes one vulnerable package (S7).
- The `StoredSetting` table and mapping stay, so that legacy databases keep their schema until the importer of phase 4 reads them.
- Card-reader hardware is out of scope; a future card payment goes through `IPaymentGateway` (ADR 006).
