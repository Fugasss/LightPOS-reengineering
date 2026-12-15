# LightPOS re-engineering

This is a fork of [NickAcPT/LightPOS](https://github.com/NickAcPT/LightPOS) (MIT),
re-engineered for the course SFT7303 *Software Development Management and Reengineering*.
The goal is a maintainable, tested and automatically released point-of-sale application,
reached by upgrading the 2018 code in stages instead of rewriting it.

**Status:** in progress. The application is still the legacy WinForms version on .NET Framework 4.8; see [CHANGELOG.md](CHANGELOG.md) for what has changed so far.
The legacy state is tagged `v0-legacy-baseline`.

This application is not for real sales. Card payments and receipt printing will be simulated and labelled as mocks.

## Key changes

The detailed list of changes is in [CHANGELOG.md](CHANGELOG.md).

| Area | Change |
|---|---|
| Platform | .NET 10 (LTS) instead of .NET Framework 4.5, with no known vulnerable package. |
| Build | A clean clone builds with one command, `dotnet build`. The UI library is part of the repository, the projects use the SDK format with central package versions and lock files, and the LibZ packaging step is gone. |
| Quality | The baseline is measured with pinned tools (`scripts/metrics.ps1`, results in `docs/evidence/baseline/summary.md`). |
| Tests | Characterisation tests pin the behaviour of the legacy backend, including its defects, before anything is changed. They run in CI on every push. |
| Security | The `BinaryFormatter` configuration cache is gone (S1), and payment methods are no longer loaded from any DLL in the working directory (S2). |
| Payments | Cash and MOCK card payments (in-process simulator or the `LightPOS.PaymentMock` HTTP service), idempotent and safe on timeouts; receipts are MOCK text files. No real payment ever happens. |
| Data | A new EF Core data layer with versioned migrations, money in integer cents and a safe import of legacy databases with a verified backup and a rehearsed rollback (`docs/rollback.md`). The forms switch to it in phase 6. |
| Findings | All 30 findings of the analysis have a status and evidence in `docs/FINDINGS.md`; most are reproduced by a test. |
| Development | Commit messages are checked by a `commit-msg` hook that rejects attribution trailers. Enable it with `git config core.hooksPath .githooks`. |

## Building

Requirements: Windows and the .NET 10 SDK (the version in `global.json`). To run a build, the .NET 10 Desktop Runtime is needed; the SDK includes it.

```powershell
dotnet build LightPOS.sln -c Release
dotnet test --solution LightPOS.sln -c Release --no-build
```

Start `LightPOS\bin\Release\net10.0-windows\LightPOS.exe`. It creates `POS.db` in the current working directory. On the first start it asks for an administrator account.

## Credits

LightPOS and the ModernUIDoneRight UI library were written by NickAc and are published under the MIT licence (see `LICENSE` and `external/ModernUIDoneRight/LICENSE`).
