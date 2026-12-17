# Progress

The plan is in [`REENGINEERING_PLAN.md`](REENGINEERING_PLAN.md); the working rules for the assistant are kept locally, outside the repository.
One line per step. A step is checked only after its acceptance check was run and passed.
Notes record splits, deviations from the plan and anything that was not run.

## Phase 0: Set-up and baseline (branch `phase/00-setup`)

- [x] 1. Check the machine
- [x] 2. Fork, issues, Actions, `gh` default repository
- [x] 3. Tag `v0-legacy-baseline`
- [x] 4. Attribution settings and `commit-msg` hook
- [x] 5. `CLAUDE.md`, plan, `PROGRESS.md`
- [x] 6. `docs/governance.md`, estimates confirmed by the owner
- [x] 7. Vendor `ModernUIDoneRight` into `external/`
- [x] 8. Legacy solution builds on .NET Framework 4.8
- [x] 9. Synthetic legacy database fixture and its script
- [x] 10. `scripts/metrics.ps1` and baseline evidence
- [x] 11. `docs/architecture-baseline.md`
- [x] Acceptance: clean clone builds, login screen reached (screenshot from the owner), evidence committed

Notes:

- Step 1 (2026-12-15): `gh` and Visual Studio Build Tools with the .NET Framework 4.8 targeting pack were missing; the owner installed them. Found afterwards: .NET SDK 10.0.301, git 2.51.2, gh 2.106.1, Docker 29.1.2 (Linux engine), Build Tools 2022 17.14.38010.16 with reference assemblies v4.8.
- Step 2 (2026-12-16): `origin` is `Fugasss/LightPOS-reengineering`, a fork of `NickAcPT/LightPOS`. Actions were already enabled; the owner enabled issues. `gh repo set-default` points to the fork.
- Step 6 (2026-12-16): the owner set the deadline to 2026-12-18 and decided that the estimates (for manual work) do not drive the schedule; the assistant implements the plan in a supervised automatic mode. Deviation from the plan, proposed in `governance.md` section 9: the next phase branch starts from the previous phase branch while its pull request is open, so that waiting for a merge does not stop the work.
- Step 7 (2026-12-16): vendored commit `29ee8f1` unchanged, see `external/ModernUIDoneRight/SOURCE.md`. Alone it does not build on this machine: it targets .NET Framework 4.0, whose reference assemblies are not installed (MSB3644). Retargeting is part of step 8. Whether LightPOS compiles against this commit is checked in step 8.
- Step 8 (2026-12-16): builds from a fresh worktree with the command in `README.md`, exit code 0, 0 errors, 4 warnings (`docs/evidence/phase0/legacy-build.log`). The library at `29ee8f1` was enough, `master` was not needed. Two additions beyond the plan: `LightBankBackend` is excluded from the solution build (it fails at the baseline, CS1705 NHibernate 4.0 vs 4.1; removal stays in phase 2 step 3), and `LightPOS.csproj` imports the SQLite targets so that the native library lands next to the executable. Started the build output in an empty folder: it shows the first-run window "LightPOS - User Management" (`docs/evidence/phase0/first-run-window.png`, captured by the assistant with `PrintWindow`). The login screen itself needs the owner's check.
- Step 9 (2026-12-16): `scripts/create-legacy-fixture.ps1` builds `tests/fixtures/legacy/POS.db` with the legacy backend: 3 users, 2 categories, 5 products (one without category), 13 audit records, 1 sale. Output in `tests/fixtures/legacy/POS.log`. The sale needed two workarounds; the application path fails. Evidence and new hypotheses for `FINDINGS.md` in phase 1:
  - F2 confirmed by the generator: default customer gives `NullReferenceException`.
  - New F9: a sale fails even before F2, because the logged-in user comes from `GetUsers()` and `CreateSale` initialises the detached lazy `Sales` collection (`HibernateException: collection is not associated with any session`).
  - New F10: `DataManager.GetProduct(barcode)` does not fetch the category, so pricing its result throws `LazyInitializationException`.
  - New F11 (from reading): the point of sale groups products by `Category` and reads `Key.Name`, so a product without category probably throws `NullReferenceException` while the tabs are built.
  - New F12: `DataManager.AddProduct` saves `p.Category` first, so it cannot save a product without category; the fixture saves that product directly.
  - Observation: the stored sale total is unrounded (`5.1210`).
- Governance diagrams (2026-12-16, owner's request): eight Mermaid diagrams added to `governance.md` (stakeholder map, phase workflow, phase dependencies, MoSCoW pie, effort chart, Gantt schedule, change control, risk matrix). Not rendered locally: running mermaid-cli in Docker was not permitted in this session. The syntax was reviewed by hand; GitHub rendering after the push is the check.
- Step 11 before step 10 (2026-12-16): running `scripts/metrics.ps1` was not permitted in the session (it installs lizard from PyPI into `artifacts/.tools`), so the architecture document came first. It links to `docs/evidence/baseline/summary.md`, which step 10 creates.
- Step 10 (2026-12-16): `scripts/metrics.ps1` with lizard 1.26.1 and InspectCode (JetBrains.ReSharper.GlobalTools 2026.3.1, the engine of Rider's inspections, added at the owner's suggestion), both pinned and installed into `artifacts/.tools`. Results in `docs/evidence/baseline/summary.md`. Lizard skips generated `*.Designer.cs` files: with them the duplicate rate was 17.37 %, almost all in designer code; without them 5.16 %. The plan's "32 calls" are the whole UI project; 28 of them are in `Forms/`. The home directory in `inspectcode.log` was replaced by `<home>` by hand after the run; the script now does it itself.
- Acceptance (2026-12-16): clean-worktree build (step 8), login screen "LightPOS - User Login" in the owner's screenshot `docs/evidence/phase0/login-screen.png`, evidence committed.
- Phase gate: `dotnet format`, `dotnet build`, `dotnet test` and `dotnet list package --vulnerable` do not apply yet: the projects are old-style `.csproj` with `packages.config` and there are no tests. Run instead: the MSBuild build (exit code 0) and the NuGet audit warnings in `docs/evidence/baseline/vulnerable-packages.txt`. `docker compose config` starts in phase 8.
- Merge: the owner asked to open the phase 0 pull request and merge it directly, instead of merging it themselves.
- Step 3: the tag is local until the phase branch is pushed.
- Step 5, deviation (2026-12-16): by the owner's decision `CLAUDE.md` and `docs/` stay out of the repository (`.git/info/exclude`). Key changes go into `README.md` (section "Key changes"), the detailed list into `CHANGELOG.md`. Consequences: everything the plan puts under `docs/` (governance, ADRs, findings, evidence, report) exists only locally unless the owner decides otherwise; the plan's "Update `PROGRESS.md` in the same commit" becomes "update `PROGRESS.md` locally and `CHANGELOG.md` in the commit". Commit `3710484`.
- Step 5, revised (2026-12-16): the owner decided to make `docs/` public after all, so that the evidence, findings and report are in the repository. `CLAUDE.md` stays local. `README.md` and `CHANGELOG.md` keep their role. The plan's rule "update `PROGRESS.md` in the same commit" applies again.
- Step 4: the hook also rejected the first draft of its own commit message, because the body quoted the forbidden strings verbatim.

## Phase 1: Safety net (branch `phase/01-safety-net`)

- [x] 1. CI workflow on `windows-latest`
- [x] 2. Legacy backend test project and characterisation tests
- [x] 3. Tests documenting F2, F4, D2, D4, A3
- [x] 4. UI findings reproduced, `docs/FINDINGS.md`
- [x] Acceptance: every finding confirmed or rejected with evidence

Notes:

- Step 2 (2026-12-16): `tests/LightPOS.Legacy.Tests` (net48, xunit.v3 4.0.4 on Microsoft.Testing.Platform). 35 tests pass (`docs/evidence/phase1/characterisation-tests.txt`): login, permissions, prices, products, categories, audit. Deviation: the project is not in `LightPOS.sln`, because Visual Studio 2022 MSBuild 17.14 cannot load the .NET 10 SDK ("requires at least version 18.0.0 of MSBuild"). It is built and run with `dotnet test`. `global.json` (planned for phase 2) was added now, because `dotnet test` on .NET 10 needs it to select Microsoft.Testing.Platform. The F4 test (`Legacy_ProductWithoutCategory_CostsOne`) is in this step's price tests.
- Step 3 (2026-12-16): 12 more tests, 47 in total, all pass. Two hypotheses of the plan were wrong in detail and the tests document what really happens:
  - D3: the quantity sold is not stored on the product; it is not stored at all (`Products.Quantity` stays 0, `Sales` has no quantity).
  - D4: deleting a user with sales fails with `FOREIGN KEY constraint failed` and changes nothing; only a user without sales is deleted, together with their audit records.
  - Also covered: F9 (sale after login fails on the lazy `Sales` collection), D1 (no date column), D2 (selling a product again moves it to the new sale), A3 (commit on failure, shared session factory closed and still used).

- Step 4 (2026-12-16): `docs/FINDINGS.md` lists F1 to F12, D1 to D4, S1 to S7 and A1 to A7. 54 tests pass. The UI findings are reproduced by calling the form code from the tests on an STA thread (F1, F3, F5, F6, F7), against `LightPOS.exe` as built by the legacy MSBuild step. Not executed: F11 and the background-thread part of F8, because the exception ends the process and would end the test process too; S3, S5 and S6 are confirmed by code searches (`docs/evidence/phase1/code-searches.txt`). No finding was rejected; D3 and D4 are "changed".
- Acceptance (2026-12-16): every finding of section 3 has a status and evidence.

## Phase 2: Platform and library upgrade (branch `phase/02-platform`)

- [x] 1. Remove the `BinaryFormatter` cache (S1)
- [x] 2. Explicit list of payment methods instead of MEF (S2)
- [x] 3. Remove unused projects and classes (A6, ADR 008)
- [x] 4. SDK-style projects, central package management, lock files
- [x] 5. Package upgrades, `docs/migration_log.md`
- [x] 6. `net10.0` and `net10.0-windows`, replace `dot-net-transitions`
- [x] 7. Default font and DPI mode, compare windows with the baseline
- [x] 8. Nullable reference types, analyzers, NuGet audit
- [ ] Acceptance: characterisation tests pass on .NET 10, no vulnerable packages, manual checklist confirmed (tests and packages: done, PR #3; the owner's manual window checklist is pending and listed in the PR)

Notes:

- Step 1 (2026-12-16): `DataFactory` builds the configuration on every start. The two S1 tests were replaced by tests of the fixed behaviour; both failed against the old code for the right reason (`docs/evidence/phase2/s1-failing-tests.txt`) and pass now (54 tests). `scripts/smoke-start.ps1` added: it starts the build in an empty folder and waits for the LightPOS window; used as the start check of every step from now on.

- Step 2 (2026-12-16): `CurrencyManager` takes its payment methods in the constructor; `Program.Main` lists `MoneyCurrencyImpl`. The new S2 test uses the new constructor, so it cannot be run against the old code; the failing-before evidence is the phase 1 test `Legacy_PaymentPlugins_AreLoadedAndRunFromTheWorkingDirectory`, which passed on the old code (`docs/evidence/phase1/characterisation-tests.txt`). MEF remains in the UI settings manager, which only scans its own assembly; see step 3.

- ADRs 001 to 008 written before step 3 (`docs/adr/`); the plan does not assign them to a phase, and ADR 008 justifies step 3.
- Step 3 (2026-12-16): removed `LightBankBackend`, `MioReaderWrapper`, `Money` and the settings manager (UI and backend parts), which found no holder and did nothing. Newtonsoft.Json was used only there and is removed with it; one of the three vulnerable package warnings is gone. The `StoredSetting` mapping stays for the legacy schema. Build, 54 tests and the start check pass.

- Step 4 (2026-12-16): all projects are SDK-style on net48 with `PackageReference`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` and `packages.lock.json`. Everything builds with `dotnet build`; Visual Studio MSBuild is no longer needed, and the test project is back in `LightPOS.sln`. Same package versions as before; unused packages dropped (NHibernate.Mapping.Attributes, System.Data.SQLite.Linq, Transitions in Backend). Added System.Resources.Extensions, which the .NET SDK needs to embed the forms' images. The vendored library changed in the same commit, against the plan's "separate commits" rule, because no intermediate state builds: old-style projects cannot reference an SDK-style one with MSBuild 17. `AssemblyVersion("1.0.0.*")` became `1.0.0.0` (wildcards break deterministic builds; phase 9 sets the version). The unused older copy of `ProductListBoxDrawHandler.cs`, never compiled, is deleted because the SDK would compile it and it duplicates a class. The fixture generator is now `tests/fixtures/legacy/CreateLegacyFixture.csproj`; its output is unchanged. `scripts/metrics.ps1` now builds with the dotnet CLI, so the "after" build figures come from a different MSBuild than the baseline (17.14 from Visual Studio); `evaluation.md` must say so.

- Step 5, split (2026-12-16): the NHibernate 5 upgrade failed 22 characterisation tests with `ObjectDisposedException`: NHibernate 5 refuses a disposed session factory, which the legacy code disposed after every call (A3). The plan put the A3 fix in phase 4.2; the part that keeps the factory open is moved before the upgrade, as its own commit with a test that failed for the right reason (`docs/evidence/phase2/a3-failing-test.txt`). The commit-after-failure part of A3 stays for phase 4.2.

- Step 5 (2026-12-16): JetBrains.Annotations, System.Data.SQLite.Core and the NHibernate group updated, one commit each (`docs/migration_log.md`). `dotnet list package --vulnerable --include-transitive` reports no vulnerable package (`docs/evidence/phase2/vulnerable-packages.txt`). It first failed on `SharedResources.shproj`, a shared project that only the Visual Studio MSBuild can load; the project only listed images as content that was never copied, so it was removed from the solution and the images stay where they are. dot-net-transitions has no newer version and is replaced in step 6.

- Step 6 (2026-12-16): split in two commits: `dot-net-transitions` replaced by `EaseAnimation` on net48 first, then all projects moved to `net10.0-windows` in one commit (a net48 project cannot reference a net10 one, so the vendored library moves with the rest). `Backend` is `net10.0-windows` too, because it still uses WinForms (A4); `net10.0` comes with `LightPOS.Core` in phase 3. Changes needed: SDK-generated `[SupportedOSPlatform("windows")]` next to the hand-written `AssemblyInfo.cs` (CA1416), WFO1000 set to suggestion for the legacy controls (default serialisation, as on .NET Framework), `MethodInvoker` alias, and the two security tests that used CodeDom and `BinaryFormatter`, which .NET 10 does not have. 58 tests pass; the start check passes; the first-run window looks as on .NET Framework (`docs/evidence/phase2/net10-first-run-window.png`); the fixture generator gives the same output.

- Step 7 (2026-12-16): `Program.Main` sets `HighDpiMode.DpiUnaware` and Microsoft Sans Serif 8.25, the .NET Framework defaults of this application. The first-run window differs from the phase 0 capture only in the selection of the user name text (`docs/evidence/phase2/window-comparison.txt`). The other windows need a login and are in the owner's manual checklist.

- Step 8 (2026-12-16): `Directory.Build.props` makes nullable reference types, the recommended analyzers and warnings-as-errors the default for every project; NuGet audit turns NU1903 and NU1904 (high, critical) into errors everywhere (`docs/evidence/phase2/nuget-audit-check.txt`: a throwaway project with Newtonsoft.Json 11.0.2 fails). The tests follow the new rules. Deviation: `Backend`, `LightPOS` and the fixture generator opt out (over 400 nullable and analyzer warnings in code that phases 3 to 6 replace), and so does the vendored library (third-party code). `dotnet format` skips `external/` (`generated_code`), and the `charset` rule is gone because the legacy files carry a BOM; the remaining whitespace findings are fixed in a dedicated formatting commit.

## Phase 3: Core (branch `phase/03-core`)

- [x] 1. `LightPOS.Core` with the domain types (A4)
- [x] 2. Price parser and price calculator (F3, F4)
- [x] 3. `Sale`, `SaleLine`, `Cart`, `Payment` (D1 to D3)
- [x] 4. Application services with permissions and audit (S3, S6)
- [x] 5. Interfaces for repositories, unit of work, clock, current user, hasher, payments, receipts
- [x] 6. Generic host and DI in `Program.cs`, adapters for the existing forms
- [x] Acceptance: `Core` builds and tests pass on Linux, the application starts (`docs/evidence/phase3/linux-tests.txt`: 145 of 145 on ubuntu-latest; start check green on windows-latest)

Notes:

- Deviation (2026-12-16): step 1 says "move the domain types". The legacy NHibernate entities carry the defects F4 (price), D2 and D3 (sale lines) and a shape made for lazy loading. The Core types are written from the domain rules of the plan instead; the legacy entities stay in `Backend` until phase 4.6, and the legacy importer maps them. A4 is answered by `LightPOS.Core` having no UI, database or HTTP reference.
- Step 1 (2026-12-16): `src/LightPOS.Core` (`net10.0`): `Permissions` (legacy values), `User` (deactivated, never deleted), `Category` (tax as a fraction), `Product` (no category means no tax), `AuditEntry`. `tests/LightPOS.UnitTests` (`net10.0`) with 18 tests, including an architecture test that Core references only `System.*`. CI gains a `test-linux` job on `ubuntu-latest` for these tests.
- Step 2 (2026-12-16): `PriceParser` (dot or comma, at most two decimals, no thousands separators, positive, at most 9 integer digits, a reason instead of an exception) and `PriceCalculator` (line rounded to cents, midpoint away from zero; total is the sum of rounded lines). Tests written first; 61 unit tests pass. The legacy defects F3 and F4 stay pinned by the legacy tests until the forms use these classes (phase 6).
- Step 3 (2026-12-16): `Cart` (immutable line snapshots, merge on re-add, quantity at least 1), `Payment` (cash: received at least the total, change; card: reference), `Sale` (lines with name, barcode, unit price, tax rate and quantity snapshot, UTC time, cashier, payment, status; payment must equal the cart total). 82 unit tests pass.
- Step 5 before step 4 (2026-12-16): the services of step 4 need the interfaces, so they come first. `Abstractions`: `IClock`, `ICurrentUser`, `IPasswordHasher` (with a rehash result for phase 7), `IPaymentGateway` (amount, currency, idempotency key; no card data), `IReceiptPrinter`, `IUnitOfWork` and one repository per aggregate plus `IAuditLog`. `Result`/`ServiceError` carry expected failures. The tests get an in-memory store that stages writes until `SaveChangesAsync`, like a transaction.
- Step 4, split in three commits (2026-12-16). Part 1: `Authorizer` (re-reads the signed-in user on every call), `AuditWriter`, `AuthenticationService` (same error for unknown user and wrong password, failed attempts audited, rehash of old hashes), `UserService` (create, update, deactivate; first administrator only on first run; last active administrator protected; no self-deactivation; every change audited, S6). `User` became immutable so that a failed save leaves nothing behind. 114 unit tests pass.
  Part 2: `CatalogService` (products and categories; each change checks its permission and is audited with the saved values, F6; duplicate barcode refused before writing, F8; a category in use cannot be removed). 135 unit tests pass.
  Part 3: `SaleService` (cash and card; DoSale and PrintReceipt checked, S3; a declined or failed payment stores nothing and never touches the cart; every sale audited, S6). 144 unit tests pass. The card path is a first version; phase 5 adds timeouts and status queries.
- Step 6 (2026-12-16): `Program.Main` builds a generic host; `ServiceRegistration.AddLightPos` is the composition root. Registered: `SystemClock` (new project `LightPOS.Infrastructure`), `LegacyCurrentUser` (an `ICurrentUser` adapter over `GlobalStorage.CurrentUser`, so presenters and legacy forms see the same user) and the payment methods; the legacy forms take the `CurrencyManager` from the container. Not registered yet: the Core services, because their repositories come with EF Core in phase 4; the container validates on build, so registering them now would fail. Tests: composition resolves with `ValidateOnBuild`, the adapter keeps both sides in step, Infrastructure has no UI reference. 205 tests pass (145 unit, 60 legacy); the start check passes.

## Phase 4: Data layer and migration (branch `phase/04-data`)

- [x] 1. `LightPOS.Data`, EF Core, initial migration, ADR 004
- [x] 2. Repositories, rollback on failure (A3)
- [x] 3. Configurable database location
- [x] 4. Legacy importer
- [x] 5. Seed the generic customer (F2) (not needed, see notes)
- [x] 6. Switch to the new data layer, remove NHibernate and `DataManager` (done in phase 6)
- [x] 7. `docs/rollback.md`, `scripts/rollback-drill.ps1`
- [x] Acceptance: fixture imported without loss, injected failure leaves the old database usable, drill log in `docs/evidence/`

Notes:

- Plan change (2026-12-16): step 6 (switch the application to the new data layer, remove NHibernate and `DataManager`) moves to phase 6. The 32 `DataManager` calls sit in the forms, and phase 6 rewrites exactly those forms as presenters over the Core services; doing step 6 now would change every form twice. Phase 6 therefore ends with removing NHibernate, `DataManager` and `Backend`. Steps 1 to 5 and 7 do not depend on it.
- Money is stored as integer cents and tax rates as basis points (ADR 004), so Core now refuses prices with more than two decimals and tax rates with more than four.
- Step 1 (2026-12-16): `src/LightPOS.Data` with EF Core 10.0.16 on SQLite, persistence entities separate from the domain, migration `InitialSchema` (`docs/evidence/phase4/initial-schema.sql`), `dotnet-ef` 10.0.16 as a local tool (`dotnet-tools.json`). Migrations are marked as generated code. `tests/LightPOS.IntegrationTests` (9 schema tests: unique barcode and user name, check constraints, restricted deletes, money sorts by value) runs in the Linux CI job.
- Step 2 (2026-12-16): repositories and `EfUnitOfWork`: the first write opens a transaction, repositories flush inside it so new rows get ids, `SaveChangesAsync` commits; a failure or a dispose without commit rolls everything back and clears the tracker (A3). `AddLightPosData` registers them per DI scope. 14 integration tests: the Core services on SQLite store and read users, categories, products, a sale with lines, time, cashier and payment, and the audit; selling a product twice keeps both sales (D2); a failed or abandoned unit leaves nothing.
- Step 3 (2026-12-16): `DatabaseLocation`: `Database:Path` from configuration (environment variable `Database__Path`, command line, appsettings) or `%LOCALAPPDATA%\LightPOS\LightPOS.db`; the folder is created. The host resolves it and registers the data layer; nothing opens the new database until the forms use it in phase 6. 225 tests pass.
- Step 4 (2026-12-16): `LegacyImporter` with migration `LegacyImport` (tables `LegacyImports`, `LegacySales`). It opens the legacy file read-only, checks the schema, makes a backup and compares its SHA-256, imports into `<target>.importing` in one transaction keeping the legacy ids, compares counts and sums, and only then renames the file into place; the same source a second time is a no-op; an existing unrelated target is refused. Legacy money was stored as REAL and is read through double; legacy local times become UTC in a given zone; legacy password hashes are kept as `legacy-sha256$salt$hash` for the hasher of phase 7; legacy sales keep their totals in `LegacySales` because their lines and date are lost (D1 to D3); customers are counted, not imported. 11 importer tests: the fixture is imported without loss, an injected failure after any step leaves no new file and the legacy file unchanged and readable, and a retry then succeeds.
- Step 5 (2026-12-16), deviation: the new model has no customer at all (customers were never a feature: the legacy code only created a throwaway generic one). A sale needs no customer, so F2 cannot occur and nothing needs seeding.
- Step 7 (2026-12-16): `src/LightPOS.Migrator` (`lightpos-migrate import|inspect`, with `--fail-after` for drills), `docs/rollback.md`, `scripts/rollback-drill.ps1`. `smoke-start.ps1` gained `-WorkingDirectory` and `-ForbiddenTitle`, checked both ways. The drill passed (`docs/evidence/phase4/rollback-drill.log`): a failure injected after the products step leaves no new database and an unchanged legacy file; the legacy application then shows its users, not the first-run window; the real import matches all counts and sums; a second run changes nothing; after setting the new database aside, the legacy application works on the restored backup.
- Acceptance (2026-12-16): the fixture is imported without loss (counts and sums equal, `LegacyImporterTests.Fixture_IsImportedWithoutLoss` and the drill log), an injected failure leaves the old database usable (drill steps 2 and 3, five importer tests), and the drill log is in `docs/evidence/phase4/`.

## Phase 5: Payments and receipts (branch `phase/05-payments`)

- [x] 1. Cash payment (F1) (Core part in phase 3, see notes)
- [x] 2. `IPaymentGateway` and the in-process simulator
- [x] 3. `LightPOS.PaymentMock`
- [x] 4. `HttpPaymentGateway` with timeout and idempotency key
- [x] 5. `FileReceiptPrinter`
- [x] 6. Integration tests for all scenarios
- [x] Acceptance: both payment methods store a complete sale, a declined payment stores nothing (`PaymentSaleTests`, through the services and SQLite; the windows use it in phase 6)

Notes:

- Step 1 (2026-12-16): the cash rules were built in phase 3: `Payment.Cash` (received at least the total, change) and `SaleService.PayCashAsync` (`InsufficientCash`), with unit tests and the EF integration test of phase 4. The cash window uses them in phase 6, which closes F1 in the UI.
- Step 2 (2026-12-16): `IPaymentGateway` documents that terminal problems are results, not exceptions, and that a timeout is resolved by a status query. `SimulatedPaymentGateway` (Infrastructure, marked MOCK) answers by scenario (approve, decline, timeout, error) and returns the first result for a repeated idempotency key. 153 unit tests pass.
- Steps 3, 4 and 6 in one commit (2026-12-16): the tests of the mock service go through the HTTP gateway, so they belong together. `src/LightPOS.PaymentMock`: `POST /payments`, `GET /payments/{id}` (the id is the idempotency key), `GET /health`, OpenAPI at `/openapi/v1.json`, logs with key, amount, currency, status and scenario only. The timeout scenario records the charge and answers late, as a lost reply would. `HttpPaymentGateway` cancels after its timeout and then asks for the status of the same id, never posting again. 19 new integration tests: approve, decline, timeout (resolved by a status query, one charge), error, repeated key, key reused for another amount (409), validation, unknown id, unreachable terminal; and sales through the services, both terminals and SQLite: approved card and cash payments store a complete sale, a declined one stores nothing. 48 integration tests pass.
- Step 5 (2026-12-16): `FileReceiptPrinter` writes `receipt-<sale>-<time>.txt` with the MOCK notice in the first line, lines with quantity, unit price, tax and total, payment, change or card reference. Gate: build, 263 tests, format, vulnerable packages, start check all pass.

## Phase 6: MVP (branch `phase/06-mvp`)

- [x] 1. `LightPOS.Presentation`, `INavigator`, `ICurrentUser`
- [x] 2.1 Product editor
- [x] 2.2 Point of sale
- [x] 2.3 Payment picker and cash payment
- [x] 2.4 Category editor
- [x] 2.5 Login and password prompt
- [x] 2.6 User selection and user editor (F5)
- [x] 2.7 Main menu and management
- [x] 3. F6, F7, F8 with tests
- [x] 4. One message loop, async calls, busy state (A5)
- [x] 5. Global exception handling
- [x] 6. Split large custom controls where it pays off (decided against, see notes)
- [x] 7. Architecture tests (SC6) and form smoke test
- [x] Acceptance: no business logic in forms, manual checklist confirmed

Notes:

- Plan change (2026-12-16): phase 7 steps 1 and 2 (PBKDF2 hashing, legacy hashes accepted once) come first in phase 6, because the login window cannot use the new data layer without a real `IPasswordHasher`. `Pbkdf2PasswordHasher`: PBKDF2-HMAC-SHA256, 600,000 iterations from the OWASP Password Storage Cheat Sheet (`docs/evidence/phase6/owasp-pbkdf2.txt`), 16-byte random salt, format `pbkdf2-sha256$iterations$salt$hash`, `FixedTimeEquals`; legacy and weaker hashes succeed with a rehash request. An imported fixture user signs in with the legacy password and then has a PBKDF2 hash (integration test). Phase 6 also carries phase 4 step 6 (remove NHibernate, `DataManager`, `Backend`).
- Step 1, in progress (2026-12-16): `src/LightPOS.Presentation` with `INavigator`, `IApplicationStartup`, `CurrentUserSession`, the view interfaces and presenters for every window. Not yet done: presenter tests (the plan wants them first; they are the next commit), the WinForms views, the composition, and removing `Backend`. The presenters are not used by the application yet.
- Steps 2 to 5 (2026-12-16, after the owner reported that the cash window showed only a keypad, F1): all windows are passive views of their presenters, opened by `WinFormsNavigator` as modal dialogs on the one UI thread, each with its own DI scope (A5). The window code-behind was rewritten in one commit instead of one commit per window, because the windows share the new composition root and the switch from `POS.db` to the new database; a mixed state would have shown two databases. The cash window now has an amount field, the total, the change or the reason for refusal, and a confirm button (F1). `Program.Main` composes everything in `ServiceRegistration`; `DatabaseStartup` migrates the database before the login lists users; `ErrorReporting` shows a short message and writes details to `logs\errors.log`. The payment terminal is the simulator unless `Payments:Terminal=http` (phase 8 step 4 done early). A form smoke test creates and shows every window; a test found that the window scopes were disposed synchronously while the unit of work was only async-disposable, which would have thrown on every window close. The three legacy UI tests that pinned F1, F3/F6 and F5 through the old form code were removed; presenter tests cover the fixed behaviour. 311 tests pass; the first-run window opens on a new database (`docs/evidence/phase6/first-run-window.png`). Not done yet: removing `Backend`, NHibernate and `DataManager` (the forms still use its translation helper and UI extensions), the architecture test of step 7, step 6.
- Owner's manual check (2026-12-16): after the switch everything worked except the cut-off card button of the payment window. A test showed that `CurrencyButton` built its rectangle from its position in the parent; fixed with that test. Captures of the payment and cash windows are in `docs/evidence/phase6/`.
- Phase 4 step 6 (2026-12-16): `Backend`, NHibernate, FluentNHibernate, `System.Data.SQLite.Core` and `DataManager` are removed. The translation resources keep their resource name so the designers' translation helper still finds them; the window-thread helpers are deleted and the shadow panel draws on the UI thread, so the application has no hand-made thread left. The characterisation tests of the removed backend are deleted with it: the code they pinned no longer exists, and every finding they pinned (F2, F3, F4, F6, F9, F10, S1, S3, A3, ...) is fixed and tested in Core and Data. The fixture generator needed the backend too; the fixture is frozen and the README points to the last commit with the generator. The rollback drill now builds the legacy application from commit `51ccabe` in a temporary worktree and additionally starts the new application on the imported database; all checks pass (`docs/evidence/phase6/rollback-drill.log`).
- Step 6: not done on purpose. The largest custom control, `NickCustomTabControl` (396 lines), only draws tabs and holds no rule; splitting it would change much and gain nothing for this course. `UserPanel` was rewritten in step 2.6.
- Step 7: `PresentationDependencyTests` (Linux) and `ArchitectureTests` in `LightPOS.WinForms.Tests`, which reads the fields, signatures and method bodies of every window and control and refuses the data layer, Infrastructure, EF Core, SQLite, HTTP and the Core application services; a second test proves that the check sees a call inside a method body. The form smoke test shows every window.
- Acceptance (2026-12-16): no business rule, data access or permission check in a window (architecture test); presenter tests for every window; 266 tests pass (`docs/evidence/phase6/tests.txt`); format check clean; the application reaches the login window (`smoke-start`). The owner ran the application by hand and reported two UI defects, both fixed. The full checklist below was given to the owner with the pull request.

## Phase 7: Security hardening

- [x] 1. PBKDF2 password hashing (S4) (done in phase 6, see its notes)
- [x] 2. Re-hash legacy hashes after login (done in phase 6)
- [x] 3. Persistent progressive login delay (S5)
- [x] 4. Minimum password length in the service
- [x] 5. A test for every permission
- [x] 6. Dependabot and CodeQL
- [x] 7. `docs/threat-model.md`
- [x] Acceptance: S1 to S7 closed in `docs/FINDINGS.md`

Notes:

- Step 3 (2026-12-16): failed sign-ins are counted per user name in the table `SignInAttempts` (migration `SignInThrottle`), also for names that do not exist, so that the wait does not reveal which names do. The first three failures are free; then the wait doubles from 5 s up to 15 minutes. A refused attempt does not check the password and does not extend the wait; it is audited as `LoginBlocked`. A success clears the count. The password prompt counts towards the same limit. Unit tests cover the sequence of waits and the separation between users; an integration test restarts the service provider on the same database file and is still refused.
- Step 4 (2026-12-16): `UserService` refuses passwords shorter than 15 or longer than 128 characters when a user is created (first administrator included) or a password is changed. 15 follows the OWASP Authentication Cheat Sheet for passwords without a second factor, 128 is above its minimum of 64 for the maximum (`docs/evidence/phase7/owasp-password-length.txt`). Signing in does not check the length, so imported users with shorter legacy passwords can still sign in and are asked for nothing; the threat model lists this. Tests that created users with the two-letter password `pw` now use a 15-character one; they test other rules, not the length.
- Step 5 (2026-12-16): `PermissionTests` runs every service operation that needs a permission (13) three ways: with only that permission (allowed), with every other permission (refused, nothing stored, charged or printed) and signed out (refused). Writing it found S8: `CreateUser` or `ModifyUser` alone was enough to hand out every permission, own account included. The tests failed first (`docs/evidence/phase7/s8-failing-tests.txt`); `UserService` now refuses permissions the actor does not hold and any change of one's own permissions. `LastAdministrator_CannotLoseUserManagement` reached the last-administrator rule through a self-edit, which is now refused earlier; it now reaches it through a user with `ModifyUser` only, the path that remains.
- Step 6 (2026-12-16): `.github/dependabot.yml` asks for weekly update pull requests for NuGet (central versions, one directory) and the pinned actions. `.github/workflows/codeql.yml` runs CodeQL for C# with the `security-and-quality` queries on pushes to `master`, pull requests and weekly; build mode `none` lets it read the WinForms sources on Linux. The action is pinned to the commit of v4.39.7. Only files were added: Dependabot alerts and security updates are repository settings, which the owner switches on (CLAUDE.md asks before changing settings).
- Step 7 (2026-12-16): `docs/threat-model.md`, one page: trust boundaries as a Mermaid diagram, assets, threats with their answer and test, and the limits; first among them, whoever controls the Windows account controls the database, receipts, logs and the audit log. The S1 and S2 tests had gone with the legacy backend, so `ArchitectureTests.Application_LoadsNoPluginsAndUsesNoBinaryFormatter` now checks that no assembly of the application references MEF or uses `BinaryFormatter`, down to method bodies.
- Acceptance (2026-12-16): S1 to S8 are fixed in `docs/FINDINGS.md`, each with the tests named; 336 tests pass, format check clean.

## Phase 8: Containers

- [x] 1. `Dockerfile` for `LightPOS.PaymentMock`
- [x] 2. Test target in the `Dockerfile`
- [x] 3. `docker-compose.yml`
- [x] 4. Setting to use the container from the desktop application
- [x] 5. `.dockerignore` and CI job
- [x] Acceptance: the three compose commands work on a clean clone

Notes:

- Steps 1 to 3 (2026-12-16): one multi-stage `Dockerfile`. The base images are pinned by version and digest: SDK 10.0.301 (as `global.json`) and the ASP.NET 10.0.9 chiseled runtime, which has no shell and runs as the non-root user `app`. Restore uses only project and lock files, with `--locked-mode`. The chiseled image has no curl, so the health check runs the mock itself with the argument `healthcheck`, which asks `/health` and returns 0 or 1. The `tests` target builds the unit and integration tests and writes TRX and JUnit reports to `/artifacts`. `docker-compose.yml` publishes `payment-mock` on `127.0.0.1:8080` only, with a read-only root file system, no capabilities and `no-new-privileges`; `tests` is in the profile `test`, waits for the mock to be healthy and mounts `./artifacts`. With `LIGHTPOS_PAYMENT_MOCK_URL` set, the payment tests talk to the container instead of an in-process mock; stopping the container makes exactly those tests fail (`docs/evidence/phase8/tests-without-the-container.txt`).
- Step 4 (2026-12-16): the setting `Payments:Terminal` (`simulated` or `http`) and `Payments:BaseAddress` (default `http://127.0.0.1:8080/`, the compose port) exist since phase 6. The desktop host now also reads the command line and `appsettings.json` next to the executable instead of the working directory, so `LightPOS.exe --Payments:Terminal=http` is enough. Checked by starting the application with `--Database:Path=<temp>\LightPOS.db`: the database appeared there and the login window opened.
- Step 5 (2026-12-16): `.dockerignore` keeps the build context to the sources the images need (no `bin`, `obj`, `.git`, docs, WinForms projects or database files). The CI job `containers` runs the three acceptance commands on `ubuntu-latest`, prints the terminal's log and keeps the test reports as an artifact. Dependabot also watches the base images.
- Acceptance (2026-12-16): the three commands on a fresh clone of the pushed branch: the terminal became healthy on `127.0.0.1:8080`, 262 unit and 51 integration tests passed in the container against it, and `down -v` removed everything (`docs/evidence/phase8/compose-acceptance.txt`). Docker's build cache on this computer was warm; the CI job builds on a fresh runner.

## Phase 9: CI and releases

- [x] 1. `ci.yml` with `test-linux`, `test-windows`, `security`, `containers`
- [x] 2. `release` job: single-file `.exe` and ZIP, self-test, checksums
- [x] 3. Branch protection requested from the owner (2026-12-16, in the session report; the owner decides)
- [ ] Acceptance: the merge publishes a release, the owner starts both assets

Notes:

- Step 1 (2026-12-16): `test-linux` restores, format-checks, builds and tests the platform-neutral projects through the solution filter `LightPOS.Linux.slnf`, with a coverage gate: line coverage of `LightPOS.Core` at least 95 % (coverlet.MTP 10.1.1, MIT; measured 98.9 % lines, 89.2 % branches when the gate was set; a run with the threshold at 100 failed with exit code 14, so the gate does stop the build). `test-windows` builds and tests the whole solution, checks its format and starts the application. Deviation from the plan's table: the format check runs in both jobs, because the WinForms projects can only be loaded on Windows. `security` runs the vulnerable-package check on `windows-latest`, not on Linux as the plan says: on Linux the restore of the WinForms projects with `EnableWindowsTargeting` failed twice with NU1102 for `System.Diagnostics.EventLog` 10.0.16, a version that exists, while Windows restores them exactly as they are built. `containers` is unchanged from phase 8.
- Step 2 (2026-12-16): the version is `<VersionMajorMinor>.<run_number>`, `2.0.N`, in the assemblies, the login window title and the tag `v2.0.N`. `LightPOS.exe --self-test` composes the services, migrates a temporary database, makes one MOCK card sale, writes its receipt and exits with 0; tested in `SelfTestTests`, and by hand on both published forms before the job was written (single file alone in an empty folder: exit 0; folder publish: exit 0). The `release` job needs the four check jobs, runs on pushes to `master` and skips pushes that change only `docs/` or Markdown files. It verifies the lock files with a locked restore, then publishes the single file (`PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, embedded symbols) and the folder form into separate folders. A locked publish was not possible: publishing for `win-x64` adds runtime packs to the lock files of every referenced project, so the publish restores normally on the runner after the locked restore has checked the versions. It writes `THIRD-PARTY-NOTICES.txt` from the restored packages (43 packages, each with its declared licence), packs the ZIP with the licence, the notices and `packaging/START.txt`, self-tests the `.exe` alone in an empty folder and the unpacked ZIP, writes `SHA256SUMS.txt`, refuses to publish when an asset is missing, and creates the release with generated notes and the SmartScreen and hash note. A re-run finds the release of its version and does nothing. The workflow cancels superseded runs except on `master`, and the release job has its own concurrency group. Pull requests run the same job without the upload. No code uses `Assembly.Location`.
- Release (2026-12-16): the merge of phase 9 (CI run 49758965474, all five jobs green) published `v2.0.45`, marked latest, with the `.exe`, the ZIP, `LICENSE`, `THIRD-PARTY-NOTICES.txt` and `SHA256SUMS.txt`. Downloaded again: both hashes match, both forms pass `--self-test` (the `.exe` alone in an empty folder, the unpacked ZIP) and open the login window titled `LightPOS - User Login (2.0.45)` on a temporary database (`docs/evidence/phase9/release-2.0.45.txt`). The pull request that recorded this changed only documentation, so its merge must not publish a release; that is the check of the skip rule.
- Acceptance: the release is published. **Open:** the owner starts both assets on Windows (checklist in the session report). Update 2026-12-17: the owner started the `.exe` of `v2.0.57` and completed a cash sale (`docs/evidence/phase10/owner-manual-check.txt`); the ZIP was not started by hand, only by the CI self-test, so this acceptance stays open for the ZIP.

## Phase 10: Evaluation and documentation

- [x] 1. Metrics after, `docs/evidence/after/`
- [x] 2. `docs/evaluation.md`
- [x] 3. `docs/architecture.md`
- [x] 4. `docs/modernization.md`
- [x] 5. `CHANGELOG.md`
- [x] 6. `docs/demo_script.md`
- [x] 7. `docs/DEFENSE_NOTES.md`
- [x] 8. `docs/report/report.md` and PDF
- [x] 9. "Use of AI tools" section, confirmed by the owner
- [x] 10. `docs/presentation_outline.md`
- [x] 11. `README.md`
- [x] 12. Link check and clean-clone run of every documented command
- [x] Acceptance: every number in the documentation is in `docs/evidence/`

Notes:

- Step 1 (2026-12-16): `scripts/metrics.ps1 -OutDir docs/evidence/after` with the baseline tool versions (lizard 1.26.1, InspectCode 2026.3.1). The first run found 15 compiler warnings in the phase 6 window code, which the WinForms project does not treat as errors; they were fixed (`fix(ui): resolve the compiler warnings of the view code`) and the measurement repeated on that commit. `scripts/metrics-breakdown.ps1` splits lines and complex functions by project (`breakdown.md`); `tests.txt`, `tests-by-project.txt` and `coverage.txt` hold the final test and coverage runs.
- SC5 correction (2026-12-16): writing the evaluation showed that the phase 9 gate checked only Core (95 %), while SC5 asks for Core, Data and Presentation together at 85 %. `test-linux` now gates the unit-test run (Core and Presentation: 88.7 %) and the integration-test run (Data without the generated migrations: 92.0 %) at 85 % each, so their union is at least 85 % (`docs/evidence/after/coverage.txt`).
- Step 2 (2026-12-16): `docs/evaluation.md` compares the two measurements, gives SC1 to SC8 their status and evidence, and lists what got worse (size, mean complexity, three new functions above CCN 10, analyzer and InspectCode warnings) with the reason. Writing it found findings still marked "confirmed" although their code had been replaced; they now carry the status and test of the new code, and F10 got the integration test it lacked. The tests and coverage in `docs/evidence/after/` were run again after that test (342 tests).
- Step 3 (2026-12-16): `docs/architecture.md`: projects and dependencies, the dependency rules with the test that enforces each, the layers, composition and windows, a card sale as a sequence diagram taken from `PointOfSalePresenter.PayAsync` and `SaleService`, the schema and the deployment.
- Step 4 (2026-12-16): `docs/modernization.md`: five strategies, a weighted decision matrix whose weights and scores are labelled as the author's assessment (totals computed from them: B 455 of 500, then C 350, A 310, D 245, E 240), and a roadmap of nine steps that build on the current layers.
- Step 5 (2026-12-16): `CHANGELOG.md` now has a section per release in the Keep a Changelog format. `[2.0.45]` states the net change from the legacy baseline, grouped into Added, Changed, Removed, Fixed and Security, instead of the running log of every step that the file had grown into; `[Unreleased]` holds what came after the release. Compare links point to the tags `v0-legacy-baseline` and `v2.0.45`.
- Step 6 (2026-12-17): `docs/demo_script.md`, about 4.5 minutes: F3 and F1 in the legacy application (commit `51ccabe`, the last one before the windows were rebuilt, because the baseline needs .NET Framework 4.5 build tools), then a cash sale in release `v2.0.45`. Checked: `51ccabe` builds in a fresh worktree and reaches the login window (`smoke-start`); the amounts are those of `SaleServiceTests`; the messages, the receipt folder and the asset names match the code and the release. Not rehearsed: the owner runs through it once on the presentation computer.
- Step 7 (2026-12-17): `docs/DEFENSE_NOTES.md`, 32 questions in six groups (approach, architecture, data, sales and payments, security, quality and delivery) and the limitations to admit. Checked by script: every linked file and evidence path exists, and every named test exists in `tests/`. The estimate question says plainly that no actual hours were recorded, so the PERT estimates were not compared with reality.
- Step 8 (2026-12-17): `docs/report/report.md` covers problem, governance, legacy analysis, alternatives, implementation, verification, security, migration and rollback, delivery, what got worse and limitations, and links to the detailed documents. `scripts/build-report.ps1` writes `docs/report/report.pdf`: Markdig 1.6.0 (BSD-2-Clause, in a .NET file-based app pinned on its own, outside the product's central versions) renders the HTML with links pointing to the repository on GitHub, and Edge prints it headless. The section "Use of AI tools" is a draft until the owner confirms it (step 9). Building the script found S9, see below.
- S9 (2026-12-17), found while building the report script: a .NET file-based app defaults to Native AOT, which pulled `Microsoft.DotNet.ILCompiler` 10.0.9, and NuGet audit refused it (GHSA-p3jp-9v83-76w9, CVE-2026-111497, Brotli decoder). The advisory also covers the runtime packs: the pinned SDK 10.0.301 ships runtime 10.0.9, which release `v2.0.45` bundles and the MOCK terminal image runs, and which misses seven security releases (10.0.10 to 10.0.16). `dotnet list package --vulnerable` cannot see this, because the runtime is not a package reference. New `scripts/check-dotnet-runtime.ps1` reads the SDK of `global.json` and the runtime image of the `Dockerfile` and fails if a later servicing release of the channel fixed security issues; it failed first (`docs/evidence/phase10/s9-failing-check.txt`). Fix: SDK 10.0.405 (runtime 10.0.16), images `sdk:10.0.405` and `aspnet:10.0.16-noble-chiseled` pinned by digest (read from the registry; the same method reproduced both old digests), the check in the `security` job, Dependabot for the SDK. Locally SDK 10.0.405 was unpacked next to 10.0.301 from the official archive after checking its SHA-512; `dotnet.exe` itself was kept because Rider held it open. Gate, both release forms with runtime 10.0.16 and their self-tests, and the start check passed (`docs/evidence/phase10/s9-gate.txt`). Not run: the container build, because Docker was not running; the CI `containers` job builds the new images. `v2.0.45` stays affected; the merge of this phase publishes a release with the new runtime.
- Step 10 (2026-12-17): `docs/presentation_outline.md`, 13 slides for about 9 minutes with the live demonstration in the middle, the source of every number under its slide, backup slides and speaker notes. Slide 12 takes the "Use of AI tools" section of the report, which waits for the owner's confirmation (step 9).
- Mock label in the logs (2026-12-17), found while writing the README: the working rules ask for every simulated part to be labelled as a mock in the UI, the README and the logs, but the three log messages of `LightPOS.PaymentMock` began with "Payment". `PaymentMockLogTests.EveryPaymentLogMessage_SaysMock` captures the log of a charge, a repeated request and a key conflict; it failed for all three (`docs/evidence/phase10/mock-log-failing-test.txt`) and passes now. 343 tests pass.
- Step 11 (2026-12-17): `README.md` follows section 6 of the plan: badges and the payment window capture of phase 6 with its MOCK notice, origin, a before-and-after table whose values come from `docs/evaluation.md`, what changed, quick start, first run, what is mocked, a configuration table read from `ServiceRegistration` and `HttpPaymentGateway`, legacy upgrade, development, documentation index, credits and licence. The author is named by the GitHub handle, which the repository already shows. Every relative link was checked to exist.
- Step 9 (2026-12-17): the section "Use of AI tools" of the report (tool and model, stages, how the results were checked, limits) was put to the owner, who confirmed it as written; the draft note is replaced by the date of the confirmation. Slide 12 of the outline uses it.
- Step 12 (2026-12-17): `scripts/check-links.ps1` checks relative links, heading anchors and, with `-External`, web links of every tracked Markdown file; a throwaway repository with a bad path and a bad anchor made it fail as it should. A fresh clone of the pushed branch (commit `625b711`) ran every documented command (`docs/evidence/after/clean-clone.txt`): build, 343 tests, start check, `--self-test`, the legacy import of the fixture and `inspect`, the backup hash, format, vulnerable packages, the runtime check, the report build, the compose config, the hook setting and the demo preparation with the legacy build at `51ccabe`. The link check found `PROGRESS.md` linking to the local-only `CLAUDE.md`, which existed on this computer and so had passed here; the link is gone and the checker now accepts only tracked files. Not complete on the clone: the release download, stopped by hand after 13 minutes of a slow network (it passed in phase 9), and the three compose commands, because Docker was not running; CI ran them on a fresh checkout of the same commit (run 50027076777, all jobs green, the terminal log reads "MOCK payment ..."). Not run: `scripts/metrics.ps1` and the rollback drill, whose outputs are in `docs/evidence/after/` and `docs/evidence/phase6/`.
- Acceptance (2026-12-17): the measured numbers of README, report, evaluation, defence notes and outline were looked up in `docs/evidence/` (tests per project, coverage, lines, complexity, duplication, warnings, inspections, vulnerable packages, runtime versions, PBKDF2 iterations). One number had no evidence file, the 22 tests that failed in phase 2 before the A3 fix; the report and the defence notes now point to `docs/evidence/phase2/a3-failing-test.txt` instead of quoting it. The estimates (`governance.md`) and the decision matrix (`modernization.md`) are the author's assessment and are labelled so; they are not measurements.
- Release (2026-12-17): the merge of phase 10 (PR #12, CI run 50031153302, all five jobs green) published `v2.0.57`, marked latest, with the runtime 10.0.16 installed by the job; the job self-tested the `.exe` alone and the unpacked ZIP, and the published `SHA256SUMS.txt` matches its hashes (`docs/evidence/phase10/release-2.0.57.txt`). Not run here: downloading and starting both assets, because the network delivered about 10 MB in 10 minutes. `CHANGELOG.md` gives `2.0.57` its section. **Open:** the owner rehearses the demonstration.
- Owner's manual check (2026-12-17): the owner started `LightPOS-2.0.57-win-x64.exe` and completed a cash sale; the ZIP form was not started by hand. Recorded in `docs/evidence/phase10/owner-manual-check.txt`; SC2 is met without remark, and the evaluation, report and defence notes say what was checked by hand.
