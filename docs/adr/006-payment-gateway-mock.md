# ADR 006: Card payments through IPaymentGateway and a mock terminal

## Context

Card payments are a required feature (SC2), but real payments and card data are out of scope.

## Options

1. An in-process fake only.
2. `IPaymentGateway` with an in-process simulator and an HTTP client against a mock terminal service.
3. A payment provider's sandbox.

## Decision

Option 2. The simulator is the default; `LightPOS.PaymentMock` is an ASP.NET Core service that imitates a terminal and never receives card data. Scenarios: `approve`, `decline`, `timeout`, `error`; idempotency keys prevent double charges.

## Consequences

- Timeouts lead to a status query, never to a second charge.
- The payment window shows `MOCK TERMINAL - no real payment`.
- A sandbox would need accounts, secrets and network access in CI.
