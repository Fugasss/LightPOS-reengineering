# Defence notes

Likely questions with short answers. Each answer links to the code, the test or the evidence that
backs it; the numbers come from `docs/evaluation.md` and the files it names in `docs/evidence/`.

## Approach and process

**Why re-engineer instead of rewriting from scratch?**
No sale could be completed (F1, F2, F9) and there were no tests, so a rewrite would have had no
reference to compare against. The staged migration keeps a building, starting application after
every phase and lets characterisation tests pin the old behaviour first.
[ADR 001](adr/001-staged-migration.md), [modernization.md](modernization.md) (strategy B scored
455 of 500 in the weighted matrix; the weights are the author's assessment).

**Which process model did you use, and why not Scrum?**
Staged incremental with phase gates: a fixed order of risk-reducing phases, each ending in a pull
request with an acceptance check, Kanban-style flow inside a phase. Scrum assumes a team, roles
and sprint goals; the work here is a fixed technical sequence done by one developer.
[governance.md, section 5](governance.md#5-sdlc-comparison-and-choice).

**How did you estimate the work, and did the estimate hold?**
Three-point (PERT) estimates per phase, 176.3 expected hours for a developer working without an
AI assistant ([governance.md, section 8](governance.md#8-effort-estimates)). The owner did not
adopt them as the schedule: the plan was implemented by an AI assistant under supervision,
against the fixed deadline 2026-12-18. The estimates were not compared with actual hours, because
no hours of manual work were recorded.

**How were changes to the plan handled?**
Every deviation is written down with its reason in [PROGRESS.md](PROGRESS.md) before or with the
change. Examples: the A3 fix was moved before the NHibernate 5 upgrade because the characterisation
tests failed without it (phase 2, step 5; `docs/evidence/phase2/a3-failing-test.txt`); switching the forms to the new data layer was moved from phase 4 to
phase 6 so that every form changes only once.

**How do you know the findings were real?**
Phase 1 confirmed each one with a test or a code search before anything was changed
([FINDINGS.md](FINDINGS.md), `docs/evidence/phase1/`). Two hypotheses were wrong in detail (D3,
D4) and were recorded as "changed"; four new defects (F9 to F12) came up while the legacy fixture
was built (F11 by reading the code), S8 later from the permission tests, and S9 in phase 10.

## Architecture

**What does the architecture look like now?**
`WinForms -> Presentation -> Core`, `Data -> Core`, `Infrastructure -> Core` (each checked by a
test, see the next answer); Core has no UI,
database or HTTP reference and builds on Linux. [architecture.md](architecture.md).

**How do you enforce the dependency rules?**
With tests, not conventions:
`CoreDependencyTests.Core_ReferencesOnlyTheBaseClassLibrary`,
`PresentationDependencyTests.Presentation_DependsOnCoreOnly`,
`CoreDependencyTests.Infrastructure_DependsOnCoreButNoUi`
([tests/LightPOS.UnitTests/Architecture](../tests/LightPOS.UnitTests/Architecture)) and
`ArchitectureTests.Windows_UseNoDataLayerHttpOrApplicationService`, which reads fields, signatures
and method bodies of every window ([ArchitectureTests.cs](../tests/LightPOS.WinForms.Tests/ArchitectureTests.cs)).
A second test proves that the check sees a call inside a method body.

**Why MVP with a passive view, and not MVVM?**
MVVM would have meant rewriting every window in WPF and dropping the vendored UI library, which
was out of scope. A passive view keeps the windows and moves every rule into a presenter that runs
on Linux without a window. [ADR 003](adr/003-mvp-passive-view.md),
[SalePresenters.cs](../src/LightPOS.Presentation/SalePresenters.cs).

**Why keep WinForms at all?**
Changing the UI technology was out of scope: the goal was a working, tested application by the
deadline. The windows are now thin, so replacing them is a later step on the roadmap
([modernization.md](modernization.md)).

**Why .NET 10?**
Current EF Core, test tools and analyzers target modern .NET, not .NET Framework. .NET 10 is
supported until November 2028; .NET 11 would be newer but supported for a shorter time.
[ADR 002](adr/002-dotnet-10.md).

**Where are the objects composed?**
In one place, [ServiceRegistration.cs](../LightPOS/Composition/ServiceRegistration.cs), called from
`Program.Main`; every window gets its own DI scope from
[WinFormsNavigator.cs](../LightPOS/Composition/WinFormsNavigator.cs). There is no static mutable
state and no service locator (A2).

## Data and migration

**Why EF Core and SQLite, and why money as integer cents?**
SQLite keeps the single-file desktop deployment; EF Core gives versioned migrations. EF Core
stores `decimal` as text in SQLite, which sorts as text and cannot be summed in SQL, so money is
stored as integer cents and tax rates as basis points. [ADR 004](adr/004-ef-core-sqlite.md),
`SchemaTests` ([SchemaTests.cs](../tests/LightPOS.IntegrationTests/SchemaTests.cs)).

**What happens to an existing `POS.db`?**
`lightpos-migrate import` opens it read-only, checks the schema, makes a backup and verifies its
SHA-256, imports into a temporary file in one transaction, compares counts and sums, and only then
renames the file into place. A second run is a no-op.
[LegacyImporter.cs](../src/LightPOS.Data/Legacy/LegacyImporter.cs), [rollback.md](rollback.md).

**What if the import fails halfway?**
No new database appears and the legacy file is unchanged; the legacy application keeps working.
`LegacyImporterTests.InjectedFailure_LeavesNoNewDatabaseAndTheLegacyOneUsable` injects a failure
after every step, and the rollback drill does the same end to end
(`docs/evidence/phase6/rollback-drill.log`).

**What is lost in the import?**
The legacy schema never stored sale lines, quantities or dates (D1 to D3), so legacy sales keep
only their totals in `LegacySales`. Customers are counted, not imported: the new model has none.

**How is a failed save handled?**
`EfUnitOfWork` opens a transaction on the first write and commits only in `SaveChangesAsync`; a
failure or a dispose without commit rolls everything back (A3).
[EfUnitOfWork.cs](../src/LightPOS.Data/EfUnitOfWork.cs),
`RepositoryTests.FailedUnitOfWork_RollsBackEverythingAndTheNextOneWorks`.

## Sales and payments

**How was the `1,50` becoming `150` fixed?**
One parser for validation and saving: dot or comma, at most two decimals, no thousands
separators, a reason instead of an exception (F3).
[PriceParser.cs](../src/LightPOS.Core/Pricing/PriceParser.cs),
`PriceParserTests.Parse_CommaPrice_IsNotAHundredfold`,
`PresenterTests.ProductEditor_CommaPrice_IsStoredAsOneFifty_AndAuditedWithTheName`.

**How are totals rounded?**
Each line is rounded to cents, midpoint away from zero; the total is the sum of the rounded lines,
so the receipt always adds up. [PriceCalculator.cs](../src/LightPOS.Core/Pricing/PriceCalculator.cs),
`PriceCalculatorTests.Total_IsTheSumOfTheRoundedLines`.

**Can a card payment charge twice?**
No. Every payment carries an idempotency key; after a timeout the gateway asks for the status of
the same key and never posts again.
[HttpPaymentGateway.cs](../src/LightPOS.Infrastructure/Payments/HttpPaymentGateway.cs),
`PaymentMockTests.Timeout_IsResolvedByAStatusQuery_WithoutASecondCharge`.

**What happens when a card is declined?**
Nothing is stored and the cart stays as it was.
`PaymentSaleTests.DeclinedCardPayment_StoresNothing`,
`PresenterTests.PointOfSale_DeclinedCard_KeepsTheCartAndStoresNothing`.

**Is any real payment possible?**
No. The terminal is a simulator or the `LightPOS.PaymentMock` service, both marked MOCK; they never
see card data. Receipts are text files marked as not fiscal. [ADR 006](adr/006-payment-gateway-mock.md).

## Security

**How are passwords stored?**
PBKDF2-HMAC-SHA256 with 600,000 iterations (OWASP Password Storage Cheat Sheet), a 16-byte random
salt and a constant-time comparison. Legacy SHA-256 hashes are accepted once and replaced at the
next sign-in. [Pbkdf2PasswordHasher.cs](../src/LightPOS.Infrastructure/Security/Pbkdf2PasswordHasher.cs),
`LegacyImporterTests.ImportedUser_SignsInWithTheLegacyPassword_AndGetsAPbkdf2Hash`.

**What stops password guessing?**
After three failures the wait doubles from 5 seconds up to 15 minutes. The count is stored in the
database, so a restart does not reset it, and it is kept for unknown names too, so the wait does
not reveal which names exist. [SignInThrottle.cs](../src/LightPOS.Core/Application/SignInThrottle.cs),
`SignInThrottleTests.TheWait_SurvivesARestartOfTheApplication`.

**Where are permissions checked?**
In the application services, on every call, against the user as stored at that moment; the UI
only hides what the service would refuse. `PermissionTests` runs each of the 13 protected
operations with only its permission, with every other permission and signed out
([PermissionTests.cs](../tests/LightPOS.UnitTests/Application/PermissionTests.cs)).

**Did you find anything new?**
S8: `CreateUser` or `ModifyUser` alone was enough to hand out every permission, own account
included. The permission tests found it; the failing output is in
`docs/evidence/phase7/s8-failing-tests.txt`. S9: the pinned SDK shipped runtime 10.0.9, seven
security releases behind; `v2.0.45` bundles it. The package check cannot see the runtime, so a
new check compares the SDK and the image with Microsoft's release metadata
([check-dotnet-runtime.ps1](../scripts/check-dotnet-runtime.ps1)).

**What does the threat model not cover?**
Whoever controls the Windows account controls the database, receipts, logs and audit log; the
release files are not code-signed. [threat-model.md](threat-model.md).

## Quality and delivery

**How much is tested?**
342 tests: 262 unit, 52 integration, 28 WinForms (`docs/evidence/after/tests-by-project.txt`).
Line coverage: Core 98.9 %, Data 92.0 %, Presentation 75.4 %; CI gates the unit run (Core with
Presentation, 88.7 %) and the integration run at 85 % each (`docs/evidence/after/coverage.txt`).

**Why is Presentation below 85 %?**
SC5 asks for Core, Data and Presentation together, and both gated runs are above 85 %. The
lower figure is listed as a limitation in [evaluation.md](evaluation.md); a per-class breakdown
was not measured.

**The code got bigger and more complex. Is that a failure?**
35 % more lines and a mean cyclomatic complexity of 2.08 instead of 1.85. The new code carries
what the old one lacked: validation, permissions, audit, throttling, migration and a mock
terminal; 707 lines are generated migrations. The three new functions above CCN 10 hold exactly
those rules and are unit-tested. [evaluation.md, "What got worse"](evaluation.md#what-got-worse-and-why).

**Why are there more build and InspectCode warnings?**
The baseline built on .NET Framework, where the .NET analyzers did not run. They now run on the
legacy UI helpers the WinForms project kept. The new projects treat warnings as errors and have
none.

**How is a release made?**
Every merge to `master` that changes the product runs five CI jobs; the `release` job publishes a
single-file `.exe` and a ZIP, self-tests both (`LightPOS.exe --self-test`) and writes SHA-256
checksums. A merge that changes only documentation publishes nothing.
[ci.yml](../.github/workflows/ci.yml), `docs/evidence/phase9/release-2.0.45.txt`.

**What are the containers for?**
The mock payment terminal and the test run; the desktop application itself stays on Windows.
[ADR 007](adr/007-containers.md), `docs/evidence/phase8/compose-acceptance.txt`.

## Limitations to admit

- The window layout is the 2018 one and runs without DPI awareness.
- Presentation coverage is 75.4 %.
- A7 is only partly fixed: three drawing fallbacks still swallow exceptions.
- The release is not code-signed; SmartScreen warns on first start.
- Legacy sales keep only their totals, because the legacy schema had nothing more.
- Of the release, only the `.exe` was started by hand (a cash sale on `v2.0.57`); the ZIP form
  was checked by the CI self-test only.
