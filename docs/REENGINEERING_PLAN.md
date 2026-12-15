# LightPOS re-engineering plan

Audience: Claude Code, working in a fork of [`NickAcPT/LightPOS`](https://github.com/NickAcPT/LightPOS) - https://github.com/Fugasss/LightPOS-reengineering.
Working rules are in `CLAUDE.md`. This document says what to build, in which order, and how to prove that it works.

## 1. Goal

Turn an unfinished 2018 WinForms application into a maintainable, tested and automatically released one, without rewriting it from scratch. The user must be able to log in, sell products, take a payment and find the sale in the database afterwards.

### Success criteria

| ID | Criterion | How it is checked |
|---|---|---|
| SC1 | A clean clone builds with one command | CI on a fresh runner |
| SC2 | A cash sale and a mock card sale can be completed and are stored | Integration tests and a manual run |
| SC3 | All confirmed defects from section 3 are fixed, each with a regression test | `docs/FINDINGS.md` links every finding to a test |
| SC4 | No known vulnerable packages, including transitive ones | `dotnet list package --vulnerable --include-transitive` |
| SC5 | Line coverage of `Core`, `Data` and `Presentation` is at least 85 % together | Coverage gate in CI |
| SC6 | No form references `Data`, the database context or HTTP | Architecture test |
| SC7 | A legacy database can be migrated, with a backup and a tested way back | Migration tests and a rollback drill |
| SC8 | Every merge to `master` that changes the product publishes a release with a portable `.exe` and a ZIP | GitHub Releases |

### Out of scope

Fiscal compliance, real payments, real card data, barcode or card-reader hardware, stock keeping, refunds, discounts, multi-terminal use, translation into other languages, a WPF or web client. Record these in the backlog as "won't do in this project".

## 2. Baseline

| Item | Value |
|---|---|
| Upstream commit | `8ed918fe06579fa564d6734da6a2cc1c0992d2cb` (2018-09-18, `master`) |
| Platform | .NET Framework 4.5, WinForms, old-style `.csproj`, `packages.config` |
| Persistence | NHibernate 4, FluentNHibernate 2, `System.Data.SQLite` 1.0.108 |
| UI library | `ModernUIDoneRight` by the same author, MIT, referenced by a path **outside** the repository |
| Projects | `Backend`, `LightBankBackend` (not referenced by the application), `LightPOS` |
| Tests, CI, releases | none |

## 3. Findings to confirm

These come from reading the code, **not** from running it. Treat each one as a hypothesis: reproduce it with a test or a manual check, then record the result in `docs/FINDINGS.md` as confirmed or rejected. Add new findings as you discover them.

### Functional defects

| ID | Finding | Where |
|---|---|---|
| F1 | Cash payment always returns `Canceled`, and it is the only payment method, so no sale can be completed | `LightPOS/CurrencyImpl/MoneyCurrencyImpl.cs:27` |
| F2 | Saving a sale would fail anyway: the default customer is a new object with `Id = -1` and `Sales == null` | `Backend/Data/DataManager.cs:52`, `Backend/Utils/GlobalStorage.cs` |
| F3 | Price `1,50` is accepted by the validation and stored as `150`: validation replaces the comma, saving does not | `LightPOS/Forms/Products/ModifyProductForm.cs:51,102,117` |
| F4 | A product without a category costs `1`, whatever its price, because of `?? 1m` precedence | `Backend/Objects/Product.cs:28,33` |
| F5 | The "delete user" menu item never appears: the constructor checks `BaseUser` before `WithUser()` sets it | `LightPOS/Forms/Users/ModifyUserForm.cs:32` |
| F6 | The audit log can store an empty or wrong name: a background thread reads a text box that the form clears at the same time | `ModifyProductForm.cs`, `ModifyCategoryForm.cs` |
| F7 | Disposing controls while enumerating `Controls` changes the collection and skips items | `UserLoginForm.cs:62`, `SelectUserForm.cs:81` |
| F8 | A duplicate barcode only shows a warning icon; the database constraint then fails on a background thread | `ModifyProductForm.cs`, `Backend/Mapping/ProductMap.cs` |

### Data model

| ID | Finding | Where |
|---|---|---|
| D1 | A sale has no date | `Backend/Objects/Sale.cs` |
| D2 | `Sale` to `Product` is one-to-many, so selling a product again moves it from the previous sale | `Backend/Mapping/SaleMap.cs:17` |
| D3 | The quantity sold is stored on the product, and there is no price snapshot per line | `Backend/Objects/Product.cs` |
| D4 | Deleting a user cascades to their sales and audit records | `Backend/Mapping/UserMap.cs` |

### Security

| ID | Finding | Where |
|---|---|---|
| S1 | `nh.config` in the working directory is read with `BinaryFormatter`; a replaced file can execute code | `Backend/Data/DataFactory.cs:53,73` |
| S2 | MEF loads payment plug-ins from every assembly in the current directory | `Backend/Currency/CurrencyManager.cs:32` |
| S3 | The `DoSale`, `ApplyDiscount` and `PrintReceipt` permissions are never checked | `Backend/Objects/User.cs` |
| S4 | Passwords use one round of salted SHA-256, compared with `string.Equals` | `Backend/Objects/User.cs` |
| S5 | Login attempts are not limited | `LightPOS/Forms/Users/SecureUserLoginForm.cs` |
| S6 | Creating, changing and deleting users and completing sales are not audited | all `LogAction` callers |
| S7 | Outdated packages, for example `Newtonsoft.Json` 11.0.2 (CVE-2024-21907) | `packages.config` |

### Architecture and code smells

| ID | Finding | Where |
|---|---|---|
| A1 | No UI pattern: forms contain validation, calculations, data access and navigation | `LightPOS/Forms/**` |
| A2 | Static `DataManager`, `SettingsManager` and `GlobalStorage`; forms call `DataManager` directly | 32 calls at the baseline |
| A3 | `SessionTransactionWrapper.Dispose` commits even when the block threw, and disposes the shared session factory | `Backend/Data/SessionTransactionWrapper.cs:16,20` |
| A4 | The backend references WinForms, `System.Drawing` and the UI library | `Backend.csproj` |
| A5 | Windows run on hand-made threads, each with its own message loop | `Backend/Utils/Extensions.cs` |
| A6 | Dead code: `LightBankBackend`, `MioReaderWrapper`, empty settings holders, unused `Money` | whole solution |
| A7 | Swallowed exceptions (`catch { }`) | several files |

## 4. Target design

```text
src/
  LightPOS.Core/            net10.0          domain, application services, interfaces
  LightPOS.Data/            net10.0          EF Core, SQLite, migrations, legacy import
  LightPOS.Infrastructure/  net10.0          payment client, receipt file writer, password hashing, clock
  LightPOS.Presentation/    net10.0          view interfaces and presenters, no WinForms reference
  LightPOS.WinForms/        net10.0-windows  forms, controls, navigation, composition root
  LightPOS.PaymentMock/     net10.0          ASP.NET Core minimal API that imitates a card terminal
external/
  ModernUIDoneRight/        net10.0-windows  vendored UI library with its licence
tests/
  LightPOS.UnitTests/         net10.0          Core, Infrastructure, Presentation, architecture rules
  LightPOS.IntegrationTests/  net10.0          database, migrations, payment mock
  LightPOS.WinForms.Tests/    net10.0-windows  smoke test: every form can be created and disposed
docs/  scripts/  .github/workflows/  docker-compose.yml
```

### Decisions

Write one short ADR per row in `docs/adr/`: context, options, decision, consequences. These are defaults. Challenge them if the code gives a reason to.

| ADR | Decision | Main alternatives to compare |
|---|---|---|
| 001 | Staged migration: upgrade in place, then replace parts behind interfaces | Stay on .NET Framework 4.8; rewrite from scratch |
| 002 | **.NET 10 (LTS)** with its default C# version | .NET 11 (STS) |
| 003 | **MVP with a passive view** | Keep code-behind; WPF with MVVM |
| 004 | EF Core with SQLite and versioned migrations | Upgrade NHibernate and write migration scripts by hand |
| 005 | Vendor `ModernUIDoneRight` as source | Git submodule; another control library |
| 006 | Card payments through `IPaymentGateway` and a mock terminal | In-process fake only; a vendor sandbox |
| 007 | Containers for the mock terminal and the test run, **not** for the desktop UI | Windows containers; remote desktop in a container |
| 008 | Remove `LightBankBackend` and the card reader wrapper; both stay available at the baseline tag | Keep and port |

### Domain rules

- `Sale` has lines, a UTC timestamp, a cashier, a payment and a status. `SaleLine` stores a snapshot of product name, barcode, unit price, tax rate and quantity.
- `Product.UnitPrice` is net of tax, as in the legacy code. `Category.Tax` is a fraction: `0.23` means 23 %.
- Each line is rounded to two decimals, midpoint away from zero. The total is the sum of the rounded lines. Keep this in one class.
- A product without a category has a tax rate of zero.
- Cash received must be at least the total. Change is `received - total`.
- Price parsing accepts both `.` and `,` as the decimal separator, rejects thousands separators, more than two decimals, zero or negative prices, and returns an error instead of throwing.
- Users are deactivated, never deleted, so that their sales and audit records remain. The last active administrator cannot be deactivated or lose the user management permission.
- A failed or cancelled payment stores no sale and leaves the cart unchanged.
- Cart items never share a mutable object with the product catalogue.

### MVP conventions

- `IxxxView` exposes plain data and events; `xxxPresenter` takes the view and the services in its constructor.
- Views contain no WinForms types in their interfaces, so presenter tests run on Linux.
- `INavigator` opens windows. A single UI thread and a single message loop; dialogs are modal.
- `ICurrentUser` replaces `GlobalStorage.CurrentUser`.
- Presenters unsubscribe from the view when it closes.

### Mock services

| Interface | Real behaviour | Mock |
|---|---|---|
| `IPaymentMethod` (cash) | Complete: amount received, change | none needed |
| `IPaymentGateway` (card) | none | `SimulatedPaymentGateway` in-process (default) and `HttpPaymentGateway` against `LightPOS.PaymentMock` |
| `IReceiptPrinter` | none | `FileReceiptPrinter` writes a text receipt to a folder |

The card mock accepts an amount, a currency and an idempotency key. It never accepts card data. Its result is chosen by an explicit scenario: `approve` (default), `decline`, `timeout`, `error`. A repeated idempotency key returns the first result. The payment window shows `MOCK TERMINAL - no real payment`.

## 5. Phases

One branch and one pull request per phase. Each bullet under "Steps" is roughly one commit. Every commit must build and start.

### Phase 0: Set-up and baseline

Goal: the legacy application builds from a clean clone, and its state is recorded.

Steps:

1. Check the machine: Windows, .NET 10 SDK, Visual Studio Build Tools with the .NET Framework 4.8 targeting pack, `git`, `gh`, Docker. If something is missing, stop and give me the list with install commands.
2. Check that `origin` is my fork. Enable issues and Actions in the fork (both are off by default in forks; this needs me). Set the `gh` default repository.
3. Tag the upstream commit as `v0-legacy-baseline`.
4. Add `.claude/settings.json` with commit and PR attribution switched off:

   ```json
   { "attribution": { "commit": "", "pr": "", "sessionUrl": false } }
   ```

   Add `.githooks/commit-msg`, which rejects messages that contain `Co-Authored-By`, `Generated with` or `Claude-Session`, and enable it with `git config core.hooksPath .githooks`.
5. Add `CLAUDE.md`, this plan and `docs/PROGRESS.md` (a checklist of all phases and steps).
6. Write `docs/governance.md` **before** changing code: problem, stakeholders, objectives, constraints, SDLC comparison and choice, scope, prioritised backlog, effort estimates, schedule, responsibilities, change control, communication, risk register. Propose the estimates and ask me to confirm them and the deadline. Record actual effort later in a separate column.
7. Vendor `ModernUIDoneRight` into `external/`. Start from commit `29ee8f1fe381a0ecd623f033c2800655f447a665`, the last one before the final LightPOS commit. If LightPOS does not compile against it, use the library's `master`. Keep its `LICENSE` and note the source commit.
8. Make the legacy solution build: retarget to .NET Framework 4.8, reference the vendored project, remove the LibZ post-build step.
9. Create synthetic legacy data with the legacy backend: users, categories, products, audit records and, if it can be stored, a sale. Commit the `POS.db` fixture under `tests/fixtures/legacy/` together with the script that creates it.
10. Add `scripts/metrics.ps1`. Save raw output to `docs/evidence/baseline/`: lines of code, cyclomatic complexity, duplication, analyzer warnings, vulnerable packages, number of direct `DataManager.` calls from forms, churn per file, build result.
11. Write `docs/architecture-baseline.md` with Mermaid diagrams of projects, main classes and the database.

Accept when: a clean clone builds with the documented command, the application reaches the login screen (ask me for a screenshot), and the evidence is committed.

### Phase 1: Safety net

Goal: confirm the findings and protect the behaviour that works.

Steps:

1. Add a CI workflow that builds and tests on `windows-latest` for every push and pull request.
2. Add a test project for the legacy backend. Write characterisation tests for login, permissions, prices, saving products and categories, audit records.
3. Reproduce F2, F4, D2, D4 and A3 with tests that document the **current** behaviour. Name them so that the later change is obvious, for example `Legacy_ProductWithoutCategory_CostsOne`.
4. Reproduce the UI findings by hand or by calling the form code, and write `docs/FINDINGS.md`: ID, status, evidence, planned fix, test.

Accept when: every finding in section 3 is confirmed or rejected with evidence.

### Phase 2: Platform and library upgrade

Goal: the same application on .NET 10. No redesign yet.

Steps:

1. Remove the `BinaryFormatter` cache (S1). Do this first: .NET 9 and later throw on every use.
2. Replace MEF discovery with an explicit list of payment methods (S2).
3. Remove the unused projects and classes (A6, ADR 008).
4. Convert the projects to SDK style with `PackageReference`, still on .NET Framework. Add `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig` and lock files.
5. Upgrade the packages one by one: one commit per package or per tightly coupled group. Use the newest stable version that supports the target and write the old and the new version into `docs/migration_log.md`. Check the licence of every new major version.
6. Move to `net10.0` and `net10.0-windows`. Replace `dot-net-transitions` (.NET Framework only; used in `NickCustomTabControl` and `SecureUserLoginForm`) with a small timer-based animation or no animation.
7. Keep the layout stable: modern WinForms changed the default font and DPI handling, so set `Application.SetDefaultFont` and the high DPI mode explicitly. Compare every window with the baseline screenshots.
8. Turn on nullable reference types and analyzers project by project. NuGet audit fails the build for high and critical advisories.

Accept when: the characterisation tests pass on .NET 10, there are no known vulnerable packages, and I confirm the manual checklist for all windows.

### Phase 3: Core

Goal: business rules in a project without UI and database.

Steps:

1. Create `LightPOS.Core` and move the domain types. Remove the WinForms and drawing dependencies (A4).
2. Add the price parser and the price calculator with tests first (F3, F4).
3. Add `Sale`, `SaleLine`, `Cart`, `Payment` (D1 to D3) with tests for rounding, tax, change, empty cart and quantities.
4. Add the application services: `AuthenticationService`, `UserService`, `CatalogService`, `SaleService`. Permission checks and audit records live here (S3, S6).
5. Define the interfaces for repositories, unit of work, clock, current user, password hasher, payments and receipts.
6. Add a generic host with dependency injection in `Program.cs`, and adapters so that the existing forms keep working.

Accept when: `Core` builds and its tests pass on Linux as well, and the application still starts.

### Phase 4: Data layer and migration

Goal: a correct schema, versioned migrations and a safe path from a legacy database.

Steps:

1. Create `LightPOS.Data` with EF Core and an initial migration. Enforce unique barcodes, required fields, foreign keys and restricted deletes. Store money so that comparison and sorting work in SQLite, and explain the choice in ADR 004.
2. Implement the repositories. A failed unit of work rolls back (A3).
3. Put the database in a configurable location, by default `%LOCALAPPDATA%\LightPOS`.
4. Write the legacy importer: detect the old schema, make a verified backup, import into a **new** file inside a transaction, compare record counts and totals, switch only on success. Running it twice changes nothing. Never modify the legacy file.
5. Seed the generic customer once instead of creating a new object per sale (F2).
6. Switch the application to the new data layer, then remove NHibernate and the static `DataManager`.
7. Write `docs/rollback.md` and `scripts/rollback-drill.ps1`.

Accept when: the fixture from phase 0 is imported without loss, an injected failure in the middle leaves the old database usable, and the rollback drill log is in `docs/evidence/`.

### Phase 5: Payments and receipts

Goal: a sale can be completed.

Steps:

1. Cash payment: received amount, change, validation (F1).
2. `IPaymentGateway` with the in-process simulator.
3. `LightPOS.PaymentMock`: `POST /payments`, `GET /payments/{id}`, `GET /health`, an OpenAPI document, structured logs without personal data.
4. `HttpPaymentGateway` with a timeout and the idempotency key. A timeout leads to a status query, never to a blind second charge.
5. `FileReceiptPrinter`, marked as a mock.
6. Integration tests for `approve`, `decline`, `timeout`, `error` and a repeated key.

Accept when: both payment methods produce a stored sale with lines, time, cashier and payment, and a declined payment stores nothing.

### Phase 6: MVP

Goal: forms without business logic.

Steps:

1. Create `LightPOS.Presentation` with `INavigator`, `ICurrentUser` and the base types.
2. Migrate the windows one commit each, presenter tests first, in this order:
   1. product editor
   2. point of sale
   3. payment picker and cash payment
   4. category editor
   5. login and password prompt
   6. user selection and user editor (F5)
   7. main menu and management
3. Fix F6, F7 and F8 on the way, each with a test.
4. Replace the per-window threads with one message loop and async calls (A5). Show a busy state, and prevent double clicks on "save" and "pay".
5. Add global exception handling: a clear message for the user, details in the log.
6. Split the large custom controls only where it pays off. `StackBlur` is third-party style algorithm code: keep it and exclude it from complexity targets, with a note.
7. Add the architecture tests for SC6 and the form smoke test.

Accept when: no form contains data access, price parsing or permission logic, and I confirm the manual checklist.

### Phase 7: Security hardening

Steps:

1. PBKDF2 through `Rfc2898DeriveBytes.Pbkdf2`, a random salt per user and a versioned hash format that stores algorithm and iterations. Choose the iteration count from the current OWASP recommendation and cite it. Compare with `CryptographicOperations.FixedTimeEquals` (S4).
2. Accept legacy hashes once and re-hash after a successful login.
3. Progressive delay after repeated failures, stored in the database so that a restart does not reset it (S5).
4. A minimum password length in the service, not only in the form.
5. A test for every permission: allowed with it, refused without it, including direct service calls.
6. Enable Dependabot and CodeQL for the fork.
7. Write `docs/threat-model.md`: one page, with the limits of a local desktop application. Whoever controls the Windows account controls the database file.

Accept when: S1 to S7 are closed in `docs/FINDINGS.md` with links to tests.

### Phase 8: Containers

A WinForms window cannot be used from a normal container, so the desktop application stays outside. The containers hold what runs on a server and what must be reproducible.

Steps:

1. A multi-stage `Dockerfile` for `LightPOS.PaymentMock`: pinned base images, non-root user, health check.
2. A `Dockerfile` target that runs the Linux-compatible tests.
3. `docker-compose.yml`:
   - `payment-mock`: the default service, published on `127.0.0.1` only
   - `tests`: in the profile `test`, waits until `payment-mock` is healthy, writes results to `artifacts/`
4. A setting that switches the desktop application from the in-process simulator to the container.
5. `.dockerignore`, and a CI job that builds the images and runs the test profile.

Accept when these work on a clean clone:

```sh
docker compose up --build -d
docker compose --profile test run --build --rm tests
docker compose down -v
```

### Phase 9: CI and releases

Goal: every merge to `master` produces a downloadable version.

Use one workflow, `.github/workflows/ci.yml`:

| Job | Runner | Runs on | Does |
|---|---|---|---|
| `test-linux` | `ubuntu-latest` | push, PR | Format check, build and test of the `net10.0` projects, coverage gate |
| `test-windows` | `windows-latest` | push, PR | Build of the whole solution, all tests |
| `security` | `ubuntu-latest` | push, PR | Vulnerable package check |
| `containers` | `ubuntu-latest` | push, PR | `docker compose` build and test profile |
| `release` | `windows-latest` | push to `master` only, after all jobs above | Publish, package, create the GitHub Release |

Release rules:

- Version: `<major.minor from Directory.Build.props>.<github.run_number>`, for example `2.0.57`. The same version goes into the assembly, the window title and the tag.
- Skip the release if the push changes only documentation.
- Publish `LightPOS.WinForms` for `win-x64`, self-contained, in two forms built from the same commit. Neither needs .NET to be installed. Do not trim: WinForms does not support it.

  | Asset | Content |
  |---|---|
  | `LightPOS-<version>-win-x64.exe` | One portable file: `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true` (the native SQLite library must be inside), `DebugType=embedded` |
  | `LightPOS-<version>-win-x64.zip` | The normal multi-file publish output with `LICENSE`, the third-party notices and a short start guide |

- Use separate publish directories, so that files of one form do not leak into the other.
- The code must not use `Assembly.Location`: it is empty in a single-file application. Use `AppContext.BaseDirectory` for bundled files and the configured data folder for the database, never the folder of the `.exe`.
- Before uploading, test **both** forms with `--self-test`: it composes the services, migrates a temporary database, runs one simulated sale and exits with code 0. Copy the `.exe` alone into an empty directory first, to prove that it needs no other files. Unpack the ZIP and test the unpacked copy. Wait for the process and check its exit code explicitly, because PowerShell does not wait for a GUI program by default.
- Upload the `.exe`, the ZIP, `LICENSE`, the third-party notices and `SHA256SUMS.txt` with the hashes of the `.exe` and the ZIP. If any asset is missing, the job fails and publishes nothing.
- The files are not code-signed, so Windows SmartScreen may warn. Say so in the release notes and the README, together with how to check the hash.
- Create the release with generated notes and mark it as latest.
- A repeated run of the same workflow must not fail or create a second release.
- Use `permissions: contents: read` by default and `contents: write` only in the `release` job. Use only the built-in token. Pin third-party actions to a commit SHA. Look up the current versions; do not rely on memory.
- Use a concurrency group so that two releases cannot overlap.

Then ask me to enable branch protection with the four checks as required.

Accept when: the merge of this phase publishes a release, and I can download and start both the `.exe` and the unpacked ZIP on Windows.

### Phase 10: Evaluation and documentation

Steps:

1. Run `scripts/metrics.ps1` again into `docs/evidence/after/`, with the same tool versions as at the baseline.
2. `docs/evaluation.md`: before and after, the status of SC1 to SC8, what got worse (for example total lines of code), limitations.
3. `docs/architecture.md`: target diagrams, the sale sequence, the dependency rules.
4. `docs/modernization.md`: alternatives, weighted decision matrix, roadmap.
5. `CHANGELOG.md` in the Keep a Changelog format.
6. `docs/demo_script.md`: a demonstration of 3 to 5 minutes. Baseline: price `1,50` becomes `150` and the payment cannot be completed. Then the current release with a full sale.
7. `docs/DEFENSE_NOTES.md`: likely questions with short answers and links to the code.
8. `docs/report/report.md` and a PDF: the technical report for the course. Cover the problem, governance, legacy analysis, alternatives, implementation, verification, security, rollback and limitations. Link to the detailed documents instead of copying them.
9. Add a section "Use of AI tools" to the report and to the slides: which tools were used, for which stages, and how the results were checked. The course requires this. Draft it from the facts in `docs/PROGRESS.md` and ask me to confirm it.
10. `docs/presentation_outline.md`: 10 to 15 slides for a talk of 7 to 10 minutes.
11. Replace `README.md` (section 6).
12. Check all links and run every command in the documentation on a clean clone.

Accept when: every number in the documentation can be found in `docs/evidence/`.

## 6. README structure

Write it last, in English, from measured facts:

1. Title, one-sentence description, CI and release badges, a screenshot.
2. Origin: fork of `NickAcPT/LightPOS`, MIT, re-engineered for SFT7303. Link to the latest release.
3. **Before and after** table. Suggested rows: platform, build from a clean clone, known vulnerable packages, tests and coverage, completing a sale, price `1,50`, UI structure, direct data access from forms, password storage, sale history, delivery. Values come from `docs/evaluation.md`.
4. What changed and why: architecture, data, security, quality, delivery. Three to five bullets each, at most.
5. Quick start: download a release (single `.exe` or ZIP); build from source; start the mock terminal with Docker Compose.
6. First run: how the administrator is created. No default password.
7. What is mocked: card terminal and receipt printer. A clear statement that the application must not be used for real sales.
8. Configuration table.
9. Upgrading a legacy database, backup and rollback.
10. Development: tests, formatting, metrics, project structure.
11. Documentation index.
12. Credits: NickAc for LightPOS and ModernUIDoneRight; the author of the re-engineering; third-party licences.
13. License.

## 7. Risks

| Risk | Reaction |
|---|---|
| The legacy solution does not build after two working sessions | Stop, report what blocks it and propose options. Do not start the rewrite without a baseline |
| The vendored UI library does not work on .NET 10 | Fix it in `external/` in separate commits; replace single controls only as a last resort |
| The designer breaks forms | Keep `InitializeComponent` untouched where possible; check the designer after each migrated form |
| The scope grows | New ideas go to the backlog, not into the current phase |
| Not enough time | Cut in this order: splitting custom controls, HTTP gateway in the desktop application, the menu and management windows in MVP. Never cut tests, migration safety, CI or the evaluation |

## 8. Definition of done

- SC1 to SC8 are met, or the gap is explained in `docs/evaluation.md`.
- All phases are merged into `master` through pull requests with green checks.
- The latest release starts on a clean Windows machine and completes a cash sale.
- The repository contains no secrets, personal data or machine-specific paths.
