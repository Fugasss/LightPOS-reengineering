# Changelog

All notable changes to this fork are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Releases will follow the version scheme `<major.minor>.<build>` once automated releases exist.

The legacy state of the application is tagged `v0-legacy-baseline`
(upstream `NickAcPT/LightPOS` commit `8ed918fe06579fa564d6734da6a2cc1c0992d2cb`, 2018-09-18).

## [Unreleased]

### Added

- Releases: every merge to `master` publishes `LightPOS-<version>-win-x64.exe` (one portable file)
  and `LightPOS-<version>-win-x64.zip`, self-contained, tested with `--self-test`, with
  `SHA256SUMS.txt`, the licence and the third-party notices. Pull requests run the same packaging
  without the upload.
- `LightPOS.exe --self-test`, the version `2.0.<build>` in the login window, and
  `scripts/third-party-notices.ps1`.
- CI jobs `test-linux` (with line-coverage gates of 85 % for Core with Presentation and for Data),
  `test-windows`, `security` and `containers`.
- `Dockerfile`, `docker-compose.yml` and `.dockerignore`: the MOCK payment terminal as a
  non-root, health-checked container on `127.0.0.1:8080`, and the platform-neutral tests as a
  container that runs against it and writes TRX and JUnit reports to `artifacts/`.
- `docs/threat-model.md`: what is protected, from whom, and where the protection ends.
- A test that no part of the application uses MEF plug-in loading or `BinaryFormatter` (S1, S2).
- `.github/dependabot.yml` (weekly NuGet and GitHub Actions updates) and
  `.github/workflows/codeql.yml` (CodeQL code scanning of the C# sources).
- `.githooks/commit-msg`: rejects commit messages that contain co-author trailers,
  tool signatures or session links. Enable it once per clone with
  `git config core.hooksPath .githooks`.
- `.claude/settings.json`: switches off commit and pull request attribution
  for Claude Code, which is used as a development assistant in this project.
- `README.md`: a description of the re-engineering, its key changes and the build command.
- This changelog.
- `docs/REENGINEERING_PLAN.md`: the phases of the re-engineering and their acceptance checks.
- `docs/PROGRESS.md`: the checklist of all phases and steps, with notes on deviations.
- `docs/governance.md`: stakeholders, SDLC choice, backlog, effort estimates,
  the schedule up to the deadline of 2026-12-18, responsibilities, change control
  and risk register.
- `docs/evidence/governance/code-size.txt`: raw output behind the code size figures.
- `external/ModernUIDoneRight/`: the UI library by NickAc (MIT), vendored as source
  from commit `29ee8f1`. Upstream LightPOS referenced a DLL outside its repository,
  so a clean clone could not build.

- `scripts/create-legacy-fixture.ps1` and `tests/fixtures/legacy/`: a synthetic legacy
  database created with the legacy backend, for the legacy importer and its tests.
- `docs/architecture-baseline.md`: projects, classes, windows, database and the sale path of
  the legacy application as Mermaid diagrams.
- `scripts/metrics.ps1`: measures lines, complexity, duplication, build warnings, vulnerable
  packages, InspectCode inspections, `DataManager` calls from the UI and churn, with pinned
  tools; the baseline is in `docs/evidence/baseline/`.
- `.github/workflows/ci.yml`: builds the solution on `windows-latest` for every push and pull
  request; actions are pinned to commit SHAs.
- `tests/LightPOS.Legacy.Tests`: characterisation tests of the legacy backend (login, permissions,
  prices, catalogue, audit, sales, user removal and the session wrapper). Each test uses its own
  database in a temporary folder.
- `global.json`: pins the .NET SDK and selects Microsoft.Testing.Platform for `dotnet test`.
- `docs/FINDINGS.md`: every finding with its status, evidence, planned fix and test.
- Form and security characterisation tests: cash payment, price with a comma, the delete-user
  menu item, audit names, control disposal, `nh.config` and payment plug-in loading.
- `scripts/smoke-start.ps1`: starts the built application in an empty folder and checks that its
  window appears.
- `docs/adr/`: architecture decision records 001 to 008.
- `src/LightPOS.Core`: the domain model without UI, database or HTTP dependencies, and
  `tests/LightPOS.UnitTests`, which also run on Linux in CI.
- `PriceParser` and `PriceCalculator` in Core: prices accept a dot or a comma and at most two
  decimals; lines are rounded to cents and a product without a category is not taxed (F3, F4).
- `Cart`, `Sale`, `SaleLine` and `Payment` in Core: a sale keeps a snapshot of every line, the
  quantity, the UTC time, the cashier and the payment (D1 to D3).
- Interfaces in Core for repositories, unit of work, clock, current user, password hashing, card
  payments and receipts, and a `Result` type for expected failures.
- `AuthenticationService` and `UserService` in Core: permission checks in the service, audit of
  sign-in, failed sign-in, sign-out and every user change (S3, S6); users are deactivated instead of
  deleted, and the last administrator is protected.
- `CatalogService` in Core: product and category changes check their permission and are audited
  with the saved values (F6); a duplicate barcode is refused before anything is written (F8).
- `SaleService` in Core: cash and card sales need the DoSale permission, receipts the PrintReceipt
  permission (S3); a declined or failed payment stores nothing; every sale is audited (S6).
- `src/LightPOS.Infrastructure` and a generic host in `Program.Main`; objects are composed in
  `ServiceRegistration` instead of static state.
- `src/LightPOS.Data`: EF Core on SQLite with a versioned migration; money in integer cents, tax
  in basis points, time in UTC milliseconds; uniqueness, check constraints and restricted deletes in
  the schema. `tests/LightPOS.IntegrationTests` tests it on real database files.
- Repositories and a unit of work on EF Core: a unit either commits completely or rolls back
  completely (A3).
- The location of the new database is configurable (`Database:Path`, for example the environment
  variable `Database__Path`); the default is `%LOCALAPPDATA%\LightPOS\LightPOS.db`.
- `LegacyImporter`: imports a legacy database into a new file after a verified backup, compares
  counts and sums, switches only on success and never writes to the legacy file; a second run does
  nothing.
- `lightpos-migrate`, `docs/rollback.md` and `scripts/rollback-drill.ps1`: the migration of a legacy
  database, the way back, and a drill that rehearses both.
- `SimulatedPaymentGateway`: an in-process MOCK card terminal with the scenarios approve, decline,
  timeout and error; a repeated idempotency key returns the first result.
- `src/LightPOS.PaymentMock`: a MOCK card terminal as an ASP.NET Core minimal API with OpenAPI,
  health check and the scenarios approve, decline, timeout and error.
- `HttpPaymentGateway`: after a timeout it asks the terminal for the payment status instead of
  charging again.
- `FileReceiptPrinter`: a MOCK receipt printer that writes text files, marked as not fiscal.
- `src/LightPOS.Presentation`: presenters and view interfaces for every window (MVP, passive
  view), tested on Linux.
- `PermissionTests`: every service operation with and without its permission, called directly.
- Architecture tests: Presentation depends on Core only, and no window or control uses the data
  layer, EF Core, HTTP or an application service, method bodies included.

### Changed

- The desktop application reads its settings also from the command line and from an
  `appsettings.json` next to the executable, for example `--Payments:Terminal=http` to use the
  terminal container.
- New and changed passwords need 15 to 128 characters, checked in `UserService`, so the first-run
  window, the user editor and any other caller get the same rule.
- After three failed sign-ins for a user name, every further attempt waits, doubling from 5 s up
  to 15 minutes. The count is stored in the database, so a restart does not reset it (S5).
- The legacy backend (`Backend`, NHibernate, FluentNHibernate, `DataManager`, `GlobalStorage`) is
  removed. The translation resources and the UI helpers it held moved into the WinForms project;
  the helpers that started windows on their own threads are gone, and the panel shadow is drawn on
  the UI thread.
- `tests/LightPOS.Legacy.Tests` became `tests/LightPOS.WinForms.Tests`: the characterisation tests
  of the removed backend went with it (their findings are fixed and tested in Core and Data), the
  window, composition and architecture tests stay.
- `scripts/rollback-drill.ps1` builds the legacy application from its last commit and also checks
  that the new application opens an imported database.
- Every window is a passive view of a presenter and works on the new data layer and the Core
  services. The data now lives in `%LOCALAPPDATA%\LightPOS\LightPOS.db`; an existing `POS.db` is
  brought over with `lightpos-migrate import`.
- The cash window has an amount field, shows the change or why the amount is refused, and
  confirms the sale (F1). Card payments use the MOCK terminal, labelled as such.
- All windows are modal dialogs on one UI thread instead of threads with their own message loops
  (A5); unexpected errors show a short message and are written to `logs\errors.log`.

- New code builds with nullable reference types, the recommended .NET analyzers and warnings as
  errors; high and critical NuGet advisories fail the build.
- The application sets its DPI mode (unaware) and default font (Microsoft Sans Serif 8.25)
  explicitly, so that the layout stays as on .NET Framework.
- The application, the backend, the vendored UI library and the tests run on .NET 10
  (`net10.0-windows`). A build needs the .NET 10 Desktop Runtime instead of .NET Framework.
- NHibernate 4.1.1 to 5.7.1 (GHSA-fg4q-ccq8-3r5q), FluentNHibernate 2.0.3 to 3.5.0,
  System.Data.SQLite.Core 1.0.108 to 1.0.119 and JetBrains.Annotations 11.1.0 to 2026.2.0. Details
  in `docs/migration_log.md`.
- All projects use the SDK project format with `PackageReference`, central package versions
  (`Directory.Packages.props`), shared settings (`Directory.Build.props`), `.editorconfig` and lock
  files. The solution builds with `dotnet build`; the build output moved to `bin\Release\net48\`.
- CI restores in locked mode, checks the formatting, builds, looks for vulnerable packages, runs
  the tests and checks that the application starts.

- All projects, including the vendored UI library, target .NET Framework 4.8 instead of 4.0 and 4.5.
  The 4.0 and 4.5 targeting packs are no longer part of current Visual Studio Build Tools.
- `LightPOS` and `Backend` reference the vendored `ModernUIDoneRight` project instead of a DLL
  outside the repository.
- `LightPOS` copies the native SQLite library (`x86/`, `x64/`) into its output, which
  previously had to be done by hand.
- `LightBankBackend` is no longer built with the solution: it does not compile at the baseline
  because it references NHibernate 4.0 while `Backend` uses 4.1. It is not used by the
  application and will be removed.

- `.gitattributes`: files in `.githooks/` keep LF line endings, so that the
  hook runs under the POSIX shell that Git for Windows uses.
- `.gitignore`: ignores the personal `.claude/settings.local.json`.

### Security

- Passwords are hashed with PBKDF2-HMAC-SHA256, 600,000 iterations (OWASP), a random salt per
  password and a constant-time comparison. Imported legacy hashes work once and are replaced at the
  next sign-in (S4).
- The NHibernate configuration is no longer cached in `nh.config` with `BinaryFormatter`.
  A file planted in the working directory could decide which database was opened, and
  `BinaryFormatter` can run code while reading (S1).

- Payment methods are listed in `Program.Main` instead of being discovered with MEF in every
  assembly of the working directory. A DLL placed next to the application was loaded and run (S2).

### Fixed

- A user allowed only to create or modify users could give any user, themselves included, every
  permission (S8). Users can now grant only permissions they hold and cannot change their own.
- The second payment button was cut off and only partly clickable: `CurrencyButton` built its
  rectangle from its position in the panel instead of its own size. It never showed in the legacy
  application, which had only one payment method.
- No sale could be completed: the cash payment always cancelled (F1). Prices typed with a comma
  were stored a hundred times too high (F3). The delete-user item never appeared (F5). The audit
  log stored empty product names (F6). Duplicate barcodes failed on a background thread (F8). A
  product without a category broke the point of sale (F11).
- The shared NHibernate session factory is no longer disposed after every database call. NHibernate 4
  ignored it; NHibernate 5 throws (A3, first part).

### Removed

- dot-net-transitions, which supports .NET Framework only. A small timer-based animation
  (`EaseAnimation`) keeps the tab highlight and the password window fade-in.
- `SharedResources.shproj`: a shared project that only listed images; the dotnet CLI cannot load it.
  The images stay in `SharedResources/`.
- `LightBankBackend`, which no project used and which did not compile, the unused card reader
  wrapper `MioReaderWrapper` and the unused `Money` class (ADR 008).
- The settings manager: it found no setting holder and loaded and saved nothing. Newtonsoft.Json,
  used only there and affected by CVE-2024-21907, goes with it.

- The LibZ post-build step, which needed a separately downloaded tool and failed without it.
- The text of the original 2018 README: it described a build process that no longer applies.
  It remains available at the tag `v0-legacy-baseline`.
