# Evaluation

Before and after the re-engineering of LightPOS, measured with the same script and tool versions
(lizard 1.26.1, InspectCode 2026.3.1). Every number below comes from a file in `docs/evidence/`;
the file is named next to it.

- Before: upstream commit `8ed918f` as vendored at `c88ced5`, `docs/evidence/baseline/`.
- After: commit `62946a6`, `docs/evidence/after/` (code metrics), and commit `c164607` for the
  tests and coverage, which only added one test.

## Before and after

| Metric | Before | After | Change | Source |
|---|---|---|---|---|
| Application projects | Backend, LightBankBackend, LightPOS | LightPOS, Core, Data, Infrastructure, Presentation, Migrator, PaymentMock | layered | `scope.txt`, `breakdown.md` |
| Application `.cs` files | 94 | 104 | +10 | `summary.md` |
| Lines without designer files (physical / code) | 6455 / 5114 | 8710 / 6787 | +35 % / +33 % | `summary.md` |
| of which generated EF Core migrations | 0 | 707 / 572 | | `breakdown.md` |
| Functions (lizard) | 320 | 474 | +154 | `summary.md` |
| Cyclomatic complexity, mean / max | 1.85 / 17 | 2.08 / 17 | worse / same | `summary.md` |
| Functions with CCN above 10 | 2 | 5 | +3 | `summary.md`, `breakdown.md` |
| Duplicate code (lizard) | 5.16 % | 3.65 % | better | `duplication.txt` |
| Build errors / distinct warnings | 0 / 4 | 0 / 30 | worse, see below | `build.log` |
| Vulnerable package warnings | 3 | 0 | fixed | `vulnerable-packages.txt` |
| `DataManager.` calls in forms / UI project | 28 / 32 | 0 / 0 | removed | `datamanager-calls.txt` |
| InspectCode issues: error / warning / note | 0 / 78 / 174 | 0 / 179 / 217 | worse, see below | `inspections.csv` |
| Automated tests | 0 (no test project in `scope.txt`) | 342: 262 unit, 52 integration, 28 WinForms | | `tests-by-project.txt` |
| Line coverage, Core / Presentation / Data | not measured | 98.9 % / 75.4 % / 92.0 % | | `coverage.txt` |
| CI, containers, releases | none | 5 CI jobs, 2 images, release `v2.0.45` | | `docs/evidence/phase8/`, `docs/evidence/phase9/` |

Lines per project after the change (`breakdown.md`): the WinForms project kept its size (4194 to
4265 lines), the old backend (2049 lines) and `LightBankBackend` (212) are gone, and the new
layers add Core 1205, Data 1046 plus 707 of generated migrations, Presentation 932,
Infrastructure 302, Migrator 92 and PaymentMock 161 lines.

## Success criteria

| ID | Criterion | Status | Evidence |
|---|---|---|---|
| SC1 | A clean clone builds with one command | **met** | CI builds every push on fresh runners: run 49758965474 passed all five jobs (`docs/evidence/phase9/release-2.0.45.txt`); the compose commands ran on a fresh clone (`docs/evidence/phase8/compose-acceptance.txt`); the documented commands ran on a fresh clone (`docs/evidence/after/clean-clone.txt`) |
| SC2 | A cash and a mock card sale can be completed and are stored | **met** | `PaymentSaleTests` (card through both MOCK terminals), `RepositoryTests.ServicesOnTheDataLayer_StoreAndReadEverything` (cash), `--self-test` of both release files (`release-2.0.45.txt`). The owner ran the application by hand and reported two UI defects, both fixed; the owner completed a cash sale with the `.exe` of `v2.0.57` and with the ZIP of `v2.0.66` (`docs/evidence/phase10/owner-manual-check.txt`) |
| SC3 | All confirmed defects fixed, each with a regression test | **met, one partly** | `docs/FINDINGS.md`: 30 findings of the analysis and 2 found later (S8, S9) are fixed; A7 is partly fixed (three drawing fallbacks remain) |
| SC4 | No known vulnerable packages, transitive included | **met** | `vulnerable-packages.txt`: 0; the `security` job checks every push. The runtime is not a package: release `v2.0.45` bundles runtime 10.0.9, which misses seven security releases (S9). Fixed after the release (runtime 10.0.16, `docs/evidence/phase10/`), and the `security` job now checks the runtime too; `v2.0.45` itself stays affected |
| SC5 | Line coverage of Core, Data and Presentation at least 85 % together | **met** | Unit run 88.7 % for Core with Presentation, integration run 92.0 % for Data, each gated at 85 % in CI (`coverage.txt`) |
| SC6 | No form references Data, the database context or HTTP | **met** | `ArchitectureTests.Windows_UseNoDataLayerHttpOrApplicationService` reads fields, signatures and method bodies; `datamanager-calls.txt`: 0 |
| SC7 | A legacy database can be migrated, with a backup and a tested way back | **met** | `LegacyImporterTests`; rollback drill, all checks passed (`docs/evidence/phase6/rollback-drill.log`) |
| SC8 | Every merge to `master` that changes the product publishes a release | **met** | `v2.0.45` with `.exe`, ZIP and checksums; a documentation-only merge published nothing (`docs/PROGRESS.md`, phase 9) |

## What got worse, and why

- **Size.** 35 % more lines without designer files. The application now has layers, validation,
  permission checks, audit, a migration tool and a mock terminal that it did not have; 707 lines
  are generated migrations. Test code is not counted.
- **Complexity.** The mean cyclomatic complexity rose from 1.85 to 2.08, and three new functions
  are above 10 (`breakdown.md`): `UserService.UpdateUserAsync` and
  `AuthenticationService.SignInAsync` (13 each) carry the permission, last-administrator and
  throttling rules that were missing before; `UserEditorPresenter.LoadAsync` (11) handles three
  editor modes. All three are covered by unit tests. The two old ones (`StackBlur.Process`, 17, and
  `PriceKeypadControl.GetRectangleText`, 12) are untouched drawing code.
- **Build warnings.** 30 distinct warnings instead of 4. The baseline built on .NET Framework,
  where the .NET code analyzers did not run; now they run on the UI helpers taken over from the
  legacy code (`EnumUtils`, `TranslationHelper`, drawing controls). The new projects treat warnings
  as errors and have none; the WinForms project does not, because of that legacy code.
- **InspectCode.** 179 warnings instead of 78. The largest groups are `UnusedParameter.Local` (48;
  the lines in `inspections.csv` are mostly event subscriptions such as `(s, e) => ...` that ignore
  their arguments) and `LocalizableElement` (17, English texts in the new view and composition
  code, which has no translation keys).

## Limitations

- The window layout is the 2018 one; the forms run without DPI awareness to keep it.
- Presentation has the lowest coverage (75.4 %); the gate is met by the combination with Core.
- The release files are not code-signed.
- The database, receipts and logs are plain files of the Windows account
  (`docs/threat-model.md`).
- The manual checks in the Windows UI were done by the owner during phase 6 and on both release
  forms: the `.exe` of `v2.0.57` and the ZIP of `v2.0.66` (same application), each with a cash
  sale.
