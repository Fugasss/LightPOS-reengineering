# Changelog

All notable changes to this fork are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions are
`<major.minor>.<build>`: the major and minor number from `Directory.Build.props`, the build number
of the CI run that published the release.

The legacy state of the application is tagged `v0-legacy-baseline`
(upstream `NickAcPT/LightPOS` commit `8ed918fe06579fa564d6734da6a2cc1c0992d2cb`, 2018-09-18).

## [Unreleased]

## [2.0.81] - 2026-12-17

### Fixed

- Saving a product without a barcode or a name, or a category without a name, showed the generic
  .NET message "The value cannot be an empty string or composed entirely of whitespace."; the
  message now names the missing field, for example "A product needs a barcode."

## [2.0.75] - 2026-12-17

### Added

- A back arrow in the top-left corner of every window. The windows are full-screen without a
  title bar, so until now Alt+F4 was the only way back to the previous screen; on the first
  window the arrow ends the application.

## [2.0.66] - 2026-12-17

The application is the same as in `2.0.57`; only a test changed.

### Fixed

- A race in an importer test: it copied a database in WAL mode while its connection was open,
  which once gave a malformed copy in CI. The copy is now made with `VACUUM INTO`.

## [2.0.57] - 2026-12-17

The evaluation and documentation release; it also moves to the .NET 10.0.16 runtime (S9).

### Added

- `docs/evaluation.md`, `docs/architecture.md` and `docs/modernization.md`.
- `docs/evidence/after/`: the code measured again with the tools of the baseline, and
  `scripts/metrics-breakdown.ps1`, which splits lines and complex functions by project.
- An integration test that a product found by its barcode carries its category and can be priced
  (F10).
- `docs/demo_script.md`, `docs/DEFENSE_NOTES.md`, `docs/presentation_outline.md` and the course
  report `docs/report/report.md` with its PDF, built by `scripts/build-report.ps1`.
- `scripts/check-dotnet-runtime.ps1` (see Security) and `scripts/check-links.ps1`, which checks the
  links of every tracked Markdown file.

### Changed

- The coverage gate follows SC5: line coverage of at least 85 % for Core with Presentation (unit
  tests) and for Data (integration tests), instead of 95 % for Core alone.
- `docs/FINDINGS.md` gives every finding the status and the test of the new code.
- `README.md` describes the finished application: before and after, quick start, configuration,
  what is mocked and the documentation index.
- The demonstration uses the latest release instead of `2.0.45`.

### Security

- The .NET SDK is 10.0.405 and the MOCK terminal image runs ASP.NET Core 10.0.16. The release
  `2.0.45` bundles runtime 10.0.9, which misses seven security releases (S9); this release
  bundles 10.0.16. The `security` job now also fails when the pinned SDK or the runtime image
  misses a security release, which the package check cannot see.

### Fixed

- The log messages of the MOCK payment terminal start with "MOCK", so a log read on its own
  cannot be taken for real payments.
- 15 compiler warnings in the window code: view events and properties that hide obsolete members
  of `Form` and `Control` say so, and an unchecked cast is a pattern match.

## [2.0.45] - 2026-12-16

The first release: the 2018 application re-engineered in stages, from the legacy baseline to a
layered, tested and automatically released .NET 10 application.

### Added

- Releases on every merge to `master` that changes the product: `LightPOS-<version>-win-x64.exe`
  (one portable file) and `LightPOS-<version>-win-x64.zip`, both self-contained and tested with
  `LightPOS.exe --self-test` before the upload, with `SHA256SUMS.txt`, the licence and the
  third-party notices. The version is shown in the login window.
- `src/LightPOS.Core`: the domain (`Product`, `Category`, `User`, `Permissions`), pricing
  (`PriceParser`, `PriceCalculator`), sales (`Cart`, `Sale`, `SaleLine`, `Payment`) and the
  services `AuthenticationService`, `UserService`, `CatalogService` and `SaleService`, without UI,
  database or HTTP dependencies.
- `src/LightPOS.Data`: EF Core on SQLite with versioned migrations, money in integer cents, tax in
  basis points and UTC times; repositories and a unit of work that commits completely or not at
  all.
- `src/LightPOS.Presentation`: a presenter and a view interface for every window (MVP, passive
  view).
- `src/LightPOS.Infrastructure`: clock, PBKDF2 password hashing, the in-process MOCK card
  terminal, the HTTP terminal client and MOCK text receipts.
- `src/LightPOS.PaymentMock`: a MOCK card terminal as an ASP.NET Core service with OpenAPI, and
  `Dockerfile` and `docker-compose.yml` to run it and the tests in containers.
- `lightpos-migrate` with `docs/rollback.md` and `scripts/rollback-drill.ps1`: imports a legacy
  `POS.db` after a verified backup, never writes to it, and rehearses the way back.
- Tests: unit tests (also on Linux), integration tests on real database files, window and
  architecture tests; each test creates its own database.
- CI on every push and pull request: `test-linux` with a coverage gate, `test-windows`, `security`,
  `containers` and `release`; CodeQL and Dependabot.
- Settings on the command line, in `appsettings.json` next to the executable or as environment
  variables, for example `--Payments:Terminal=http` and `--Database:Path=...`.
- Documentation: `docs/REENGINEERING_PLAN.md`, `docs/PROGRESS.md`, `docs/governance.md`,
  `docs/FINDINGS.md`, `docs/architecture-baseline.md`, `docs/adr/` 001 to 008,
  `docs/migration_log.md`, `docs/threat-model.md` and the measured evidence in `docs/evidence/`.
- `.githooks/commit-msg`, which rejects attribution trailers in commit messages.

### Changed

- The application runs on .NET 10 instead of .NET Framework 4.5. All projects use the SDK format
  with central package versions and lock files; a clean clone builds with `dotnet build`.
- Every window is a passive view of a presenter. The windows are modal dialogs on one UI thread
  instead of threads with their own message loops (A5); unexpected errors show a short message and
  are written to `logs\errors.log`.
- The data lives in `%LOCALAPPDATA%\LightPOS\LightPOS.db` instead of `POS.db` in the working
  directory.
- The cash window has an amount field, shows the change or why the amount is refused, and confirms
  the sale (F1).
- Users are deactivated instead of deleted, and the last administrator cannot lose user
  management.
- The UI library `ModernUIDoneRight` is part of the repository instead of a DLL outside it.
- The layout keeps the 2018 look: DPI-unaware, Microsoft Sans Serif 8.25 as the default font.

### Removed

- The legacy backend: `Backend`, NHibernate, FluentNHibernate, `System.Data.SQLite`,
  `DataManager` and `GlobalStorage`.
- `LightBankBackend`, the card reader wrapper `MioReaderWrapper`, the `Money` class and the
  settings manager, which were unused or did nothing (ADR 008), and Newtonsoft.Json with them.
- dot-net-transitions (replaced by a small `EaseAnimation`), the LibZ post-build step, the shared
  project `SharedResources.shproj` and the `Debug-NoDB` configuration.
- The text of the 2018 README; it remains at the tag `v0-legacy-baseline`.

### Fixed

- No sale could be completed: the cash payment always cancelled (F1), and storing a sale failed on
  the customer and the user's lazy collection (F2, F9).
- Prices typed with a comma were stored a hundred times too high (F3); a product without a category
  cost 1 (F4) and could not be saved (F12) or broke the point of sale (F11).
- The delete-user item never appeared (F5); the audit log stored empty product names (F6);
  clearing the user tiles left half of them undisposed (F7); a duplicate barcode failed on a background
  thread (F8); a product found by barcode could not be priced (F10).
- Sales had no date, selling a product again moved it out of the earlier sale, and the quantity
  and the price were not kept (D1 to D3); deleting a user failed or deleted their audit records
  (D4).
- A failed database block was committed, and the shared session factory was closed after one use
  (A3).
- The card payment button was cut off and only partly clickable.

### Security

- Passwords are hashed with PBKDF2-HMAC-SHA256, 600,000 iterations, a random salt and a
  constant-time comparison; legacy hashes are replaced at the next sign-in (S4). New passwords need
  15 to 128 characters.
- After three failed sign-ins for a user name, every further attempt waits, doubling from 5 s to
  15 minutes, also after a restart (S5).
- Every operation checks its permission in the service, and each permission is tested (S3); users
  can grant only permissions they hold and cannot change their own (S8). Sign-ins, user changes
  and sales are audited (S6).
- No `BinaryFormatter` configuration cache (S1) and no plug-in loading from the working directory
  (S2).
- No package with a known vulnerability (S7); NuGet audit fails the build on high and critical
  advisories.

[Unreleased]: https://github.com/Fugasss/LightPOS-reengineering/compare/v2.0.81...HEAD
[2.0.81]: https://github.com/Fugasss/LightPOS-reengineering/compare/v2.0.75...v2.0.81
[2.0.75]: https://github.com/Fugasss/LightPOS-reengineering/compare/v2.0.66...v2.0.75
[2.0.66]: https://github.com/Fugasss/LightPOS-reengineering/compare/v2.0.57...v2.0.66
[2.0.57]: https://github.com/Fugasss/LightPOS-reengineering/compare/v2.0.45...v2.0.57
[2.0.45]: https://github.com/Fugasss/LightPOS-reengineering/compare/v0-legacy-baseline...v2.0.45
