# ADR 003: MVP with a passive view

## Context

Forms validate, parse prices, save, audit and navigate (A1); the defects F3, F5, F6 and F8 come from that. Presenter logic must be testable on Linux (`CLAUDE.md`, architecture rules).

## Options

1. Keep code-behind and add tests through the UI.
2. MVP with a passive view: a form implements a view interface, shows data and raises events; a presenter holds the logic.
3. Rewrite in WPF with MVVM.

## Decision

MVP with a passive view. View interfaces contain no WinForms types; presenters live in `LightPOS.Presentation` (`net10.0`).

## Consequences

- Each form gets a view interface and a presenter, migrated one at a time (phase 6).
- Option 1 keeps the logic untestable without a desktop; option 3 replaces all forms and the vendored UI library, which is out of scope.
