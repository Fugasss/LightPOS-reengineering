# Architecture decision records

One record per decision: context, options, decision, consequences. Status `accepted` unless stated.

| ADR | Decision |
|---|---|
| [001](001-staged-migration.md) | Staged migration: upgrade in place, then replace parts behind interfaces |
| [002](002-dotnet-10.md) | .NET 10 (LTS) with its default C# version |
| [003](003-mvp-passive-view.md) | MVP with a passive view |
| [004](004-ef-core-sqlite.md) | EF Core with SQLite and versioned migrations |
| [005](005-vendor-ui-library.md) | Vendor ModernUIDoneRight as source |
| [006](006-payment-gateway-mock.md) | Card payments through `IPaymentGateway` and a mock terminal |
| [007](007-containers.md) | Containers for the mock terminal and the tests, not for the desktop UI |
| [008](008-remove-dead-projects.md) | Remove LightBankBackend, the card reader wrapper and other dead code |
