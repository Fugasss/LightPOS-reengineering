# LightPOS re-engineering

This is a fork of [NickAcPT/LightPOS](https://github.com/NickAcPT/LightPOS) (MIT),
re-engineered for the course SFT7303 *Software Development Management and Reengineering*.
The goal is a maintainable, tested and automatically released point-of-sale application,
reached by upgrading the 2018 code in stages instead of rewriting it.

**Status:** in progress. The WinForms application runs on .NET 10 with a new layered architecture (Core, Data, Presentation); see [CHANGELOG.md](CHANGELOG.md) for what has changed so far.
The legacy state is tagged `v0-legacy-baseline`.

This application is not for real sales. Card payments and receipt printing are simulated and labelled as mocks.

## Key changes

The detailed list of changes is in [CHANGELOG.md](CHANGELOG.md).

| Area | Change |
|---|---|
| Platform | .NET 10 (LTS) instead of .NET Framework 4.5, with no known vulnerable package. |
| Build | A clean clone builds with one command, `dotnet build`. The UI library is part of the repository, the projects use the SDK format with central package versions and lock files, and the LibZ packaging step is gone. |
| Quality | The baseline is measured with pinned tools (`scripts/metrics.ps1`, results in `docs/evidence/baseline/summary.md`). |
| Architecture | Every window is a passive view of a presenter (MVP). Business rules and permission checks live in Core services, the windows reach nothing but their presenter, and architecture tests enforce it. The NHibernate backend, its static state and the hand-made UI threads are gone. |
| Tests | Characterisation tests pinned the legacy behaviour before it was changed; unit, integration and window tests now run in CI on every push, the platform-neutral ones also on Linux. |
| Security | Passwords are hashed with PBKDF2-HMAC-SHA256 (600,000 iterations) and need 15 to 128 characters; legacy hashes are upgraded at the next sign-in. Repeated failed sign-ins wait longer and longer, even after a restart. Every permission is checked in the services and tested, and nobody can grant permissions they do not hold. Dependabot and CodeQL watch the dependencies and the code. The limits are in `docs/threat-model.md`. |
| Payments | Cash and MOCK card payments (in-process simulator or the `LightPOS.PaymentMock` HTTP service), idempotent and safe on timeouts; receipts are MOCK text files. No real payment ever happens. |
| Data | An EF Core data layer with versioned migrations and money in integer cents, used by the whole application. Legacy databases are imported safely with a verified backup and a rehearsed rollback (`docs/rollback.md`). |
| Findings | All 30 findings of the analysis have a status and evidence in `docs/FINDINGS.md`. Completing a sale works again: the cash window takes the amount and gives the change (F1). |
| Releases | Every merge to `master` runs the checks on Linux and Windows, the containers and a coverage gate, then publishes a versioned release (`2.0.<build>`) with a portable `.exe` and a ZIP. Both are tested with `--self-test` before the upload and come with SHA-256 checksums. |
| Development | Commit messages are checked by a `commit-msg` hook that rejects attribution trailers. Enable it with `git config core.hooksPath .githooks`. |

## Download

Every merge to `master` publishes a [release](https://github.com/Fugasss/LightPOS-reengineering/releases/latest)
with two forms of the same program for 64-bit Windows 10 and 11. Neither needs .NET to be installed.

| File | What it is |
|---|---|
| `LightPOS-<version>-win-x64.exe` | One portable file. Start it from any folder. |
| `LightPOS-<version>-win-x64.zip` | The same program as a folder, with the licence, the third-party notices and `START.txt`. Unpack all of it, then start `LightPOS.exe`. |

The files are not code-signed, so Windows SmartScreen may warn that the publisher is unknown. Check
the file against `SHA256SUMS.txt` of the release first:

```powershell
(Get-FileHash .\LightPOS-<version>-win-x64.exe -Algorithm SHA256).Hash
```

`LightPOS.exe --self-test` checks the program on this computer without opening a window: it makes
one MOCK sale in a temporary database and exits with code 0.

## Building

Requirements: Windows and the .NET 10 SDK (the version in `global.json`). To run a build, the .NET 10 Desktop Runtime is needed; the SDK includes it.

```powershell
dotnet build LightPOS.sln -c Release
dotnet test --solution LightPOS.sln -c Release --no-build
```

Start `LightPOS\bin\Release\net10.0-windows\LightPOS.exe`. It keeps its data in `%LOCALAPPDATA%\LightPOS\LightPOS.db` (`Database__Path` overrides it). On the first start it asks for an administrator account.

### Card payments through the terminal container

By default card payments use a MOCK terminal inside the application. To use the MOCK terminal of
`docker-compose.yml` instead:

```powershell
docker compose up --build -d
LightPOS\bin\Release\net10.0-windows\LightPOS.exe --Payments:Terminal=http
```

The same settings can be given as environment variables (`Payments__Terminal=http`) or in an
`appsettings.json` next to the executable. `Payments:BaseAddress` changes the address, which is
`http://127.0.0.1:8080/` by default.

### Containers

```sh
docker compose up --build -d                            # the MOCK payment terminal on 127.0.0.1:8080
docker compose --profile test run --build --rm tests    # unit and integration tests against it; reports in artifacts/
docker compose down -v
```

The desktop application is a WinForms program and does not run in a container.

To bring over the data of the legacy application, close it and run
`lightpos-migrate import --legacy C:\path\to\POS.db` (in `src\LightPOS.Migrator\bin\Release\net10.0\`); see `docs/rollback.md`.

## Credits

LightPOS and the ModernUIDoneRight UI library were written by NickAc and are published under the MIT licence (see `LICENSE` and `external/ModernUIDoneRight/LICENSE`).
