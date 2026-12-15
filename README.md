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
| Build | A clean clone builds with one command. The UI library is part of the repository, all projects target .NET Framework 4.8, and the LibZ packaging step is gone. |
| Quality | The baseline is measured with pinned tools (`scripts/metrics.ps1`, results in `docs/evidence/baseline/summary.md`). |
| Tests | Characterisation tests pin the behaviour of the legacy backend, including its defects, before anything is changed. They run in CI on every push. |
| Security | The `BinaryFormatter` configuration cache is gone (S1), and payment methods are no longer loaded from any DLL in the working directory (S2). |
| Findings | All 30 findings of the analysis have a status and evidence in `docs/FINDINGS.md`; most are reproduced by a test. |
| Development | Commit messages are checked by a `commit-msg` hook that rejects attribution trailers. Enable it with `git config core.hooksPath .githooks`. |

## Building

Requirements: Windows, Visual Studio 2022 or its Build Tools with the .NET desktop build tools and the .NET Framework 4.8 targeting pack.

```powershell
& "$(& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find MSBuild\**\Bin\MSBuild.exe)" LightPOS.sln -restore -p:RestorePackagesConfig=true -p:Configuration=Release
```

Run the tests after the build, with the .NET 10 SDK:

```powershell
dotnet test --project tests/LightPOS.Legacy.Tests -c Release
```

Start `LightPOS\bin\Release\LightPOS.exe`. It creates `POS.db` in the current working directory. On the first start it asks for an administrator account.

## Credits

LightPOS and the ModernUIDoneRight UI library were written by NickAc and are published under the MIT licence (see `LICENSE` and `external/ModernUIDoneRight/LICENSE`).
