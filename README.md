# LightPOS

A Windows point-of-sale application for small shops, re-engineered from 2018 code into a layered,
tested and automatically released .NET 10 application.

[![CI](https://github.com/Fugasss/LightPOS-reengineering/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/Fugasss/LightPOS-reengineering/actions/workflows/ci.yml)
[![CodeQL](https://github.com/Fugasss/LightPOS-reengineering/actions/workflows/codeql.yml/badge.svg?branch=master)](https://github.com/Fugasss/LightPOS-reengineering/actions/workflows/codeql.yml)
[![Release](https://img.shields.io/github/v/release/Fugasss/LightPOS-reengineering)](https://github.com/Fugasss/LightPOS-reengineering/releases/latest)

![The payment window with the MOCK terminal notice](docs/evidence/phase6/payment-picker.png)

> **Not for real sales.** Card payments go to a MOCK terminal and receipts are MOCK text files.
> No money is charged and no fiscal receipt is printed.

## Origin

A fork of [NickAcPT/LightPOS](https://github.com/NickAcPT/LightPOS) (MIT), re-engineered for the
course SFT7303 *Software Development Management and Reengineering*. The legacy state is tagged
`v0-legacy-baseline`. The latest version is on the
[releases page](https://github.com/Fugasss/LightPOS-reengineering/releases/latest).

## Before and after

Values from [`docs/evaluation.md`](docs/evaluation.md), which names the evidence for each.

| | Before (`v0-legacy-baseline`) | After |
|---|---|---|
| Platform | .NET Framework 4.5, NHibernate | .NET 10, EF Core on SQLite |
| Build from a clean clone | Fails: the UI library sat outside the repository | `dotnet build LightPOS.sln`, checked by CI on fresh runners |
| Known vulnerable packages | 3 warnings | 0; the .NET runtime is checked against security releases too |
| Tests and coverage | None | 342 tests; line coverage Core 98.9 %, Data 92.0 %, Presentation 75.4 % |
| Completing a sale | Impossible (F1, F2, F9) | Cash and MOCK card, stored with lines, time and cashier |
| Price `1,50` | Stored as `150` (F3) | Stored as `1.50` |
| UI structure | Forms validate, parse, save and audit | Passive views of tested presenters (MVP) |
| Data access from forms | 32 `DataManager.` calls | None, enforced by an architecture test |
| Password storage | One round of salted SHA-256 | PBKDF2-HMAC-SHA256, 600,000 iterations |
| Sale history | No date, no lines; selling a product again moved it (D1 to D3) | UTC time, one line per product with a price snapshot |
| Delivery | None | Every merge to `master` publishes a self-tested `.exe` and ZIP with checksums |

## What changed and why

**Architecture.** The rules moved out of the windows ([`docs/architecture.md`](docs/architecture.md)).
- `LightPOS.Core` holds the domain, pricing and the application services; it has no UI, database
  or HTTP reference and builds on Linux.
- Every window is a passive view of a presenter in `LightPOS.Presentation`; architecture tests keep
  the data layer, HTTP and the services out of the windows.
- Objects are composed in one place with constructor injection; one message loop, no hand-made
  threads.

**Data.** ([ADR 004](docs/adr/004-ef-core-sqlite.md), [`docs/rollback.md`](docs/rollback.md))
- EF Core on SQLite with versioned migrations; money as integer cents.
- A unit of work rolls everything back on failure; a sale stores its lines, time and cashier.
- Legacy databases are imported with a verified backup and a rehearsed rollback.

**Security.** ([`docs/threat-model.md`](docs/threat-model.md))
- PBKDF2 hashing; legacy hashes are replaced at the next sign-in; 15 to 128 characters.
- Failed sign-ins wait longer and longer, stored so that a restart does not reset it.
- Every permission is checked in the services and tested; nobody grants rights they lack.
- No plug-in loading or `BinaryFormatter`; Dependabot, CodeQL, package and runtime checks.

**Quality.** ([`docs/FINDINGS.md`](docs/FINDINGS.md))
- Characterisation tests pinned the legacy behaviour before any change.
- Each of the 32 findings has a status, its evidence and the test or check of its fix.
- Nullable reference types, analyzers and warnings as errors in the new projects.

**Delivery.**
- CI on Linux and Windows, a container job, a security job and coverage gates.
- Releases `2.0.<build>` with a portable `.exe` and a ZIP, self-tested before the upload.

## Quick start

### Download a release

Every merge to `master` publishes a [release](https://github.com/Fugasss/LightPOS-reengineering/releases/latest)
for 64-bit Windows 10 and 11. Neither form needs .NET to be installed.

| File | What it is |
|---|---|
| `LightPOS-<version>-win-x64.exe` | One portable file. Start it from any folder. |
| `LightPOS-<version>-win-x64.zip` | The same program as a folder, with the licence, the third-party notices and `START.txt`. Unpack all of it, then start `LightPOS.exe`. |

The files are not code-signed, so Windows SmartScreen may warn that the publisher is unknown.
Compare the file with `SHA256SUMS.txt` of the release first:

```powershell
(Get-FileHash .\LightPOS-<version>-win-x64.exe -Algorithm SHA256).Hash
```

`LightPOS.exe --self-test` checks the program on this computer without opening a window: it makes
one MOCK sale in a temporary database and exits with code 0.

### Build from source

Requirements: Windows and the .NET SDK of `global.json` (10.0.405 or a later 10.0 feature band).

```powershell
dotnet build LightPOS.sln -c Release
dotnet test --solution LightPOS.sln -c Release --no-build
LightPOS\bin\Release\net10.0-windows\LightPOS.exe
```

### MOCK payment terminal in Docker

```sh
docker compose up --build -d                            # the MOCK terminal on 127.0.0.1:8080
docker compose --profile test run --build --rm tests    # unit and integration tests against it; reports in artifacts/
docker compose down -v
```

Start the application with `--Payments:Terminal=http` to send card payments to that container. The
desktop application itself does not run in a container.

## First run

The first start finds no user and opens the user management window: create the administrator
there, with a password of 15 to 128 characters. There is no default account or password. The
administrator then creates the other users with only the permissions they need.

## What is mocked

| Part | Mock | Label |
|---|---|---|
| Card terminal | An in-process simulator, or the `LightPOS.PaymentMock` HTTP service. It answers approve, decline, timeout or error and never receives card data | "MOCK TERMINAL - no real payment" in the payment window; MOCK in the logs |
| Receipt printer | A text file per sale in the `receipts` folder | The first line of every receipt |

The application must not be used for real sales.

## Configuration

Settings come from `appsettings.json` next to the executable, environment variables (`:` becomes
`__`, for example `Database__Path`) and the command line (`--Database:Path=...`), the last one
winning.

| Key | Default | Meaning |
|---|---|---|
| `Database:Path` | `%LOCALAPPDATA%\LightPOS\LightPOS.db` | The database file; its folder also holds `receipts` and `logs` |
| `Sales:Currency` | `EUR` | Currency code shown on screen and on receipts |
| `Receipts:Folder` | `receipts` next to the database | Where the MOCK receipts are written |
| `Payments:Terminal` | `simulated` | `simulated` (in-process MOCK) or `http` (the `LightPOS.PaymentMock` service) |
| `Payments:BaseAddress` | `http://127.0.0.1:8080/` | Address of the MOCK service when `Payments:Terminal` is `http` |

## Upgrading a legacy database

Close the legacy application, then run the migration tool from the build output
(`src\LightPOS.Migrator\bin\Release\net10.0\`):

```powershell
lightpos-migrate import --legacy C:\path\to\POS.db
```

It opens the legacy file read-only, makes and verifies a backup, imports in one transaction,
compares counts and sums, and only then puts the new database in place. A failure at any step
leaves no new database and the legacy file unchanged. Legacy sales keep only their totals, because
the legacy schema stored nothing more. Rolling back and the drill are in
[`docs/rollback.md`](docs/rollback.md).

## Development

- **Tests.** `dotnet test --solution LightPOS.sln -c Release`. The platform-neutral projects build
  and test on Linux through `LightPOS.Linux.slnf`.
- **Formatting.** `dotnet format LightPOS.sln --verify-no-changes`; the vendored library in
  `external/` is excluded.
- **Metrics.** `scripts/metrics.ps1 -OutDir <folder>` measures size, complexity, duplication,
  build warnings and inspections with pinned tools.
- **Security.** `dotnet list LightPOS.sln package --vulnerable --include-transitive` and
  `scripts/check-dotnet-runtime.ps1`.
- **Report.** `scripts/build-report.ps1` writes `docs/report/report.pdf`.
- **Commit messages.** `git config core.hooksPath .githooks` enables the `commit-msg` hook.

| Folder | Content |
|---|---|
| `LightPOS/` | The WinForms application: windows, controls, composition root |
| `src/LightPOS.Core/` | Domain, pricing, sales, application services, interfaces |
| `src/LightPOS.Presentation/` | View interfaces and presenters |
| `src/LightPOS.Data/` | EF Core, repositories, migrations, legacy importer |
| `src/LightPOS.Infrastructure/` | Clock, password hasher, MOCK terminals, MOCK receipts |
| `src/LightPOS.Migrator/` | `lightpos-migrate` |
| `src/LightPOS.PaymentMock/` | MOCK payment terminal service |
| `tests/` | Unit, integration and WinForms tests; the legacy database fixture |
| `external/ModernUIDoneRight/` | The vendored UI library |
| `scripts/` | Metrics, start check, rollback drill, release helpers, report |

## Documentation

| Document | Content |
|---|---|
| [`docs/REENGINEERING_PLAN.md`](docs/REENGINEERING_PLAN.md) | Phases, steps, success criteria |
| [`docs/PROGRESS.md`](docs/PROGRESS.md) | What was done, with every deviation |
| [`docs/governance.md`](docs/governance.md) | Process model, backlog, estimates, schedule, risks |
| [`docs/architecture-baseline.md`](docs/architecture-baseline.md) | The legacy architecture |
| [`docs/FINDINGS.md`](docs/FINDINGS.md) | Defects with evidence, fixes and tests |
| [`docs/adr/`](docs/adr/README.md) | Architecture decisions |
| [`docs/architecture.md`](docs/architecture.md) | The current architecture |
| [`docs/migration_log.md`](docs/migration_log.md) | Package upgrades |
| [`docs/rollback.md`](docs/rollback.md) | Import, backup and rollback |
| [`docs/threat-model.md`](docs/threat-model.md) | Threats and their answers |
| [`docs/evaluation.md`](docs/evaluation.md) | Before and after, success criteria |
| [`docs/modernization.md`](docs/modernization.md) | Strategies, decision matrix, roadmap |
| [`docs/report/report.md`](docs/report/report.md) | The course report ([PDF](docs/report/report.pdf)) |
| [`docs/demo_script.md`](docs/demo_script.md), [`docs/presentation_outline.md`](docs/presentation_outline.md), [`docs/DEFENSE_NOTES.md`](docs/DEFENSE_NOTES.md) | Demonstration, slides, questions |
| [`CHANGELOG.md`](CHANGELOG.md) | Changes per release |

## Credits

- LightPOS and the ModernUIDoneRight UI library: NickAc, under the MIT licence.
- Re-engineering: [Fugasss](https://github.com/Fugasss), for SFT7303, with an AI coding assistant
  (see the report, section 12).
- Third-party packages: listed with their licences in `THIRD-PARTY-NOTICES.txt` of every release.

## License

MIT, see [`LICENSE`](LICENSE) and [`external/ModernUIDoneRight/LICENSE`](external/ModernUIDoneRight/LICENSE).
