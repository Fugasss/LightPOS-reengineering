# ADR 007: Containers for the mock terminal and the tests

## Context

The course asks for containers. A WinForms window cannot be used from a normal Linux container.

## Options

1. Containers for the mock terminal and the Linux-compatible tests.
2. Windows containers for the whole application.
3. A remote desktop inside a container.

## Decision

Option 1. `docker compose` runs `payment-mock` (published on `127.0.0.1` only) and, in the `test` profile, the tests.

## Consequences

- The desktop application stays a normal Windows program, released as an `.exe` and a ZIP.
- Windows containers would need Windows hosts in CI and give no user-visible window either.
