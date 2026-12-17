# Presentation outline

Thirteen slides for a talk of about 9 minutes, with the live demonstration of
[`demo_script.md`](demo_script.md) in the middle. Times are cumulative. Every number on a slide is
taken from [`evaluation.md`](evaluation.md) or the evidence it names; the source is given under
each slide so that it can go into the slide notes.

| # | Time | Slide | Content | Source |
|---|---|---|---|---|
| 1 | 0:00 | **Re-engineering LightPOS** | Title, course SFT7303, author, link to the repository and the latest release | |
| 2 | 0:20 | **The legacy system** | WinForms point of sale from 2018, .NET Framework 4.5, NHibernate. No tests, no CI, no releases; did not build from a clean clone. One picture: the baseline project diagram | `architecture-baseline.md` |
| 3 | 0:50 | **What was wrong** | No sale could be completed (F1, F2, F9); `1,50` stored as `150` (F3); one round of SHA-256 for passwords (S4); forms talk to the database directly (32 `DataManager.` calls). 32 findings, each confirmed by a test or a code search before any change | `FINDINGS.md`, `evidence/baseline/summary.md` |
| 4 | 1:30 | **How the project was run** | Staged incremental model with phase gates, chosen against waterfall, V-model, Scrum and Kanban. Eleven phases, one pull request each; every deviation written down. The phase dependency diagram | `governance.md` sections 5, 9, 11 |
| 5 | 2:10 | **Why re-engineer, not rewrite** | Weighted decision matrix of five strategies; staged re-engineering 455 of 500, next 350. Weights are the author's assessment | `modernization.md`, ADR 001 |
| 6 | 2:40 | **Safety net first** | Characterisation tests of the legacy backend before any change; legacy database fixture; CI from phase 1. Two hypotheses were wrong in detail (D3, D4), four new defects found (F9 to F12) | `PROGRESS.md` phase 1 |
| 7 | 3:10 | **Target architecture** | `WinForms -> Presentation -> Core`, `Data -> Core`; Core has no UI, database or HTTP reference and builds on Linux. Passive views (MVP); every rule tested by an architecture test | `architecture.md`, ADR 003 |
| 8 | 3:50 | **Live demo** (about 4 minutes) | Legacy: `1,50` becomes a hundredfold price, the cash window cannot complete a sale. Release: the same input gives 1.85 EUR, a cash sale with change, the MOCK receipt | `demo_script.md` |
| 9 | 7:50 | **Data and rollback** | EF Core on SQLite, money as integer cents. Legacy import with verified backup, one transaction, count and sum checks; an injected failure leaves the old database usable (rollback drill) | `rollback.md`, `evidence/phase6/rollback-drill.log` |
| 10 | 8:10 | **Security** | PBKDF2 600,000 iterations, stored sign-in throttle, a test for every permission (found S8), no vulnerable packages, runtime checked against .NET security releases (found S9), Dependabot, CodeQL, threat model | `threat-model.md`, `FINDINGS.md` S1 to S9 |
| 11 | 8:30 | **Before and after** | Table: tests 0 to 342; vulnerable package warnings 3 to 0; `DataManager.` calls 32 to 0; coverage Core 98.9 %, Data 92.0 %, Presentation 75.4 %; releases none to automatic. And what got worse: 35 % more lines, mean complexity 1.85 to 2.08, more analyzer warnings in the kept legacy UI code | `evaluation.md` |
| 12 | 8:50 | **Use of AI tools** | Tool, model and stages; how results were checked (acceptance check per step, failing test first, CI, evidence files, the owner's manual UI checks); limits | `report/report.md` section 12 |
| 13 | 9:10 | **Limitations and next steps** | 2018 window layout without DPI awareness; Presentation coverage 75.4 %; release not code-signed; legacy sales keep only totals. Roadmap: the first steps of `modernization.md` | `evaluation.md`, `modernization.md` |

## Backup slides

- The sale sequence diagram from `architecture.md`, for questions about the flow.
- The SC1 to SC8 table from `evaluation.md`.
- The CI jobs and the release assets with checksums (`evidence/phase9/release-2.0.45.txt`).

## Notes for the speaker

- Say "MOCK" whenever the card terminal or the receipt appears.
- If the demo fails, use the fallbacks of `demo_script.md` and move on after 30 seconds.
- Likely questions and short answers are in [`DEFENSE_NOTES.md`](DEFENSE_NOTES.md).
