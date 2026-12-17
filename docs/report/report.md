# Re-engineering LightPOS

Technical report for the course SFT7303 *Software Development Management and Reengineering*,
2026-12-17.
Repository: `Fugasss/LightPOS-reengineering`, a fork of `NickAcPT/LightPOS` (MIT).

This report summarises the work and links to the detailed documents instead of repeating them.
Every number in it comes from a file in `docs/evidence/`, named next to the number or in the
linked document.

## 1. Summary

LightPOS is a WinForms point-of-sale application from 2017 and 2018. At the baseline no sale could
be completed, a price typed as `1,50` was stored as `150`, passwords were hashed with one round of
SHA-256, and there were no tests, CI or releases.

The application was re-engineered in eleven phases, each ending in a merged pull request with an
acceptance check. The result runs on .NET 10, keeps its windows as passive views over a layered
core, stores its data through EF Core in SQLite, imports the legacy database with a backup and a
tested way back, and is released by CI as a single `.exe` and a ZIP (first `v2.0.45`, now
`v2.0.57`). All eight success criteria are met; one of 32 findings is only partly fixed
(`docs/evaluation.md`).

| | Before | After | Source |
|---|---|---|---|
| Platform | .NET Framework 4.5 | .NET 10 | `docs/adr/002-dotnet-10.md` |
| Automated tests | 0 | 342 | `docs/evidence/after/tests-by-project.txt` |
| Vulnerable package warnings | 3 | 0 | `vulnerable-packages.txt` (baseline, after) |
| `DataManager.` calls in the UI project | 32 | 0 | `datamanager-calls.txt` (baseline, after) |
| A sale can be completed | no (F1, F2, F9) | cash and MOCK card | `docs/FINDINGS.md`, `docs/evidence/phase9/release-2.0.45.txt` |
| Releases | none | `v2.0.45`, then `v2.0.57` with runtime 10.0.16, built and self-tested by CI | `docs/evidence/phase9/release-2.0.45.txt`, `docs/evidence/phase10/release-2.0.57.txt` |

## 2. Problem

The legacy application (`v0-legacy-baseline`) had three projects: `Backend` (NHibernate data
access and rules), `LightBankBackend` (unused) and `LightPOS` (11 WinForms forms). It referenced
its UI library through a path outside the repository and did not build from a clean clone.
Forms validated input, parsed prices, called the static `DataManager` directly (32 calls) and
wrote the audit log themselves. The detailed picture, with class, window and database diagrams, is
in [`docs/architecture-baseline.md`](../architecture-baseline.md).

Reading the code gave a list of suspected defects; phase 1 turned each into a test or a code
search before anything was changed.

## 3. Governance

The project was run by one developer (the owner) with an AI assistant; the owner set the scope,
the priorities and the deadline (2026-12-18). The full governance document is
[`docs/governance.md`](../governance.md): stakeholders, objectives, constraints, the choice of
the process model, a prioritised backlog (MoSCoW), three-point estimates, the schedule, change
control and the risk register.

- **Process model.** Staged incremental delivery with phase gates, compared with waterfall,
  V-model, Scrum and Kanban (section 5). Each phase has a branch, a list of steps with acceptance
  checks and a pull request; inside a phase the work flows Kanban-style.
- **Estimates.** PERT estimates sum to 176.3 expected hours for a developer without an AI
  assistant (section 8). The owner did not adopt them as the schedule. Actual hours of manual work
  were not recorded, so the estimates cannot be compared with reality.
- **Change control.** Every deviation from the plan is written down with its reason in
  [`docs/PROGRESS.md`](../PROGRESS.md). Examples: the A3 fix was moved before the NHibernate 5
  upgrade after the characterisation tests failed without it, with the failing test of the fix
  in `docs/evidence/phase2/a3-failing-test.txt`; the switch of the forms to the new data layer was moved
  from phase 4 to phase 6 so that each form changes once; PBKDF2 hashing was moved from phase 7 to
  phase 6 because the new login needed it.
- **Traceability.** Twelve pull requests, one per phase plus one that recorded the first release;
  every step is one or a few Conventional Commits that build and start.

## 4. Legacy analysis

The baseline was measured with `scripts/metrics.ps1` (lizard 1.26.1, InspectCode 2026.3.1):
94 `.cs` files, 6455 physical lines without designer files, mean cyclomatic complexity 1.85,
duplication 5.16 %, 3 vulnerable package warnings, no tests
([`docs/evidence/baseline/summary.md`](../evidence/baseline/summary.md)).

[`docs/FINDINGS.md`](../FINDINGS.md) lists 32 findings in four groups, each with its evidence and
its fix:

| Group | Count | Examples |
|---|---|---|
| Functional (F) | 12 | F1 cash payment always cancelled; F3 `1,50` stored as `150`; F9 to F12 found while building the legacy fixture |
| Data (D) | 4 | D1 a sale has no date; D2 selling a product again moves it from its previous sale |
| Security (S) | 9 | S1 `BinaryFormatter` configuration; S2 plug-ins loaded from the working directory; S4 weak hashing; S8 found in phase 7; S9, an outdated .NET runtime, found in phase 10 |
| Architecture (A) | 7 | A1 no UI pattern; A2 static data access; A3 commit after failure |

Two hypotheses were wrong in detail and are marked "changed": the quantity sold was not stored at
all (D3), and deleting a user with sales failed rather than cascaded (D4).

## 5. Alternatives and decision

Five strategies were compared in [`docs/modernization.md`](../modernization.md) with a weighted
decision matrix: keep and patch, staged re-engineering, a new desktop UI, a rewrite as a web
application, and replacement by an existing product. Staged re-engineering scored 455 of 500, the
next one 350; the weights and scores are the author's assessment, not measurements. The single
decisions are recorded as ADRs in [`docs/adr/`](../adr/README.md):

| ADR | Decision |
|---|---|
| 001 | Staged migration: every phase leaves a building, starting application |
| 002 | .NET 10 (long-term support) |
| 003 | MVP with a passive view; presenters on `net10.0` |
| 004 | EF Core with SQLite; money as integer cents, tax rates as basis points |
| 005 | Vendor the UI library into `external/` |
| 006 | Payment terminal as a simulator and a separate MOCK service |
| 007 | Containers for the MOCK terminal and the tests |
| 008 | Remove the dead projects |

## 6. Implementation

The plan is [`docs/REENGINEERING_PLAN.md`](../REENGINEERING_PLAN.md); what was done, step by step
and with every deviation, is [`docs/PROGRESS.md`](../PROGRESS.md).

| Phase | Pull request | Outcome |
|---|---|---|
| 0 Set-up and baseline | #1 | The legacy solution builds; baseline metrics; legacy database fixture |
| 1 Safety net | #2 | CI; characterisation tests; every finding confirmed with evidence |
| 2 Platform | #3 | `BinaryFormatter` and MEF removed; SDK-style projects, central package versions, lock files; .NET 10; nullable types and analyzers |
| 3 Core | #4 | `LightPOS.Core` without UI or database references: domain, pricing, sales, services with permissions and audit |
| 4 Data and migration | #5 | EF Core on SQLite, unit of work with rollback, legacy importer, rollback drill |
| 5 Payments and receipts | #6 | Payment gateway with timeout and idempotency, MOCK terminal service, file receipts |
| 6 MVP | #7 | Every window a passive view of a presenter; one message loop; NHibernate, `DataManager` and `Backend` removed |
| 7 Security | #8 | PBKDF2 hashing, stored sign-in throttle, password length, a test for every permission, Dependabot, CodeQL, threat model |
| 8 Containers | #9 | Multi-stage `Dockerfile`, `docker-compose.yml`, CI job |
| 9 CI and releases | #10, #11 | Four check jobs and a release job; release `v2.0.45` |
| 10 Evaluation | #12 | Metrics after, evaluation, architecture, this report; S9 (outdated runtime) fixed |

The target architecture is described in [`docs/architecture.md`](../architecture.md):
`WinForms -> Presentation -> Core`, `Data -> Core`, `Infrastructure -> Core`, with a test for
every rule. The windows were kept, so the users see the same layout; their code-behind now only
shows data and raises events.

## 7. Verification

- **Tests.** 342 tests: 262 unit, 52 integration (SQLite files, the MOCK terminal over HTTP), 28
  WinForms (every window is created and shown, the composition resolves, the architecture rules
  hold) (`docs/evidence/after/tests-by-project.txt`). Every bug fix began with a test that failed
  for the right reason; the failing output is in `docs/evidence/` (for example
  `phase7/s8-failing-tests.txt`).
- **Coverage.** Core 98.9 %, Data 92.0 %, Presentation 75.4 %; CI fails below 85 % for the unit run
  (Core with Presentation, 88.7 %) and the integration run (`docs/evidence/after/coverage.txt`).
- **CI.** `test-linux` (Core, Data, Presentation on Ubuntu), `test-windows` (whole solution and a
  start of the application), `security` (vulnerable packages), `containers` (compose build and
  tests) and `release`. CodeQL runs separately.
- **Manual checks.** The owner ran the application by hand during phase 6 and reported the UI
  defects the tests had missed, among them the cash window that showed only a keypad (F1) and a
  cut-off card button; both were fixed and are covered by tests. On release `v2.0.57` the owner started
  the `.exe` and completed a cash sale; the ZIP form was checked by the CI self-test only
  (`docs/evidence/phase10/owner-manual-check.txt`).
- **Success criteria.** SC1 to SC8 with their evidence are in
  [`docs/evaluation.md`](../evaluation.md#success-criteria).

## 8. Security

[`docs/threat-model.md`](../threat-model.md) names the trust boundaries, assets and threats.
S1 to S9 are fixed, each with the tests or checks named in `docs/FINDINGS.md`:

- No deserialisation of untrusted files and no plug-in loading; a test checks every assembly.
- PBKDF2-HMAC-SHA256 with 600,000 iterations (OWASP Password Storage Cheat Sheet,
  `docs/evidence/phase6/owasp-pbkdf2.txt`); legacy hashes are accepted once and replaced.
- After three failed sign-ins the wait doubles from 5 seconds up to 15 minutes, stored in the
  database.
- Passwords of 15 to 128 characters for new and changed passwords (OWASP Authentication Cheat
  Sheet, `docs/evidence/phase7/owasp-password-length.txt`).
- Permissions are checked in the services on every call; `PermissionTests` runs each protected
  operation with only its permission, with every other one and signed out.
- No vulnerable packages, checked on every push; Dependabot and CodeQL.
- The .NET runtime bundled into the release is checked against Microsoft's security releases
  (S9): release `v2.0.45` bundles runtime 10.0.9, which misses seven of them; the SDK is now
  10.0.405 with runtime 10.0.16, and the next release carries it.

The main limit: whoever controls the Windows account controls the database, receipts and logs.

## 9. Data migration and rollback

`lightpos-migrate import` copies a legacy `POS.db` into the new schema
([`docs/rollback.md`](../rollback.md)). It opens the legacy file read-only, makes a verified
backup, imports into a temporary file in one transaction, compares counts and sums, and only then
moves the file into place. A failure at any step leaves no new database and an unchanged legacy
file. The rollback drill (`scripts/rollback-drill.ps1`) injects a failure, checks that the legacy
application still works, imports for real, and starts both applications;
all checks passed (`docs/evidence/phase6/rollback-drill.log`).

What cannot be migrated is stated: the legacy schema never stored sale lines, quantities or dates,
so legacy sales keep only their totals.

## 10. Delivery

Every merge to `master` that changes the product publishes a release: a single-file `.exe` and a
ZIP, each self-tested by CI (`LightPOS.exe --self-test` makes one MOCK card sale on a temporary
database), with `THIRD-PARTY-NOTICES.txt` and SHA-256 checksums. A merge that changes only
documentation publishes nothing. The MOCK terminal and the tests also run with
`docker compose` (`docs/evidence/phase8/compose-acceptance.txt`).

## 11. What got worse, and limitations

The detail is in [`docs/evaluation.md`](../evaluation.md#what-got-worse-and-why):

- The code grew by 35 % (6455 to 8710 physical lines without designer files), of which 707 lines
  are generated migrations; the rest is validation, permissions, audit, migration and the MOCK
  terminal that the legacy code lacked.
- Mean cyclomatic complexity rose from 1.85 to 2.08; three new functions are above 10 and are
  unit-tested.
- More analyzer and InspectCode warnings, all in the legacy UI code that now runs under the .NET
  analyzers; the new projects have none.

Limitations: the 2018 window layout without DPI awareness; Presentation coverage of 75.4 %; A7
partly fixed; release files not code-signed; the ZIP form of the release was not started by hand.

The roadmap for further work is in [`docs/modernization.md`](../modernization.md#roadmap).

## 12. Use of AI tools

Confirmed by the owner on 2026-12-17.

- **Tool.** Claude Code (Anthropic), a command-line coding assistant, with the model Claude
  Opus 5.5, on the owner's Windows computer.
- **Stages.** The owner provided the re-engineering plan with its phases, success criteria and
  working rules, and set the deadline. Following the plan, the assistant did the analysis, the
  governance draft, the ADRs, the code, tests, CI, containers and documentation, in a supervised
  automatic mode that the owner chose on 2026-12-16 (`docs/governance.md`, section 9). The owner
  decided the changes of scope and gave the assistant standing permission to merge the phase pull
  requests; the assistant recorded every deviation from the plan, with its reason, in
  `docs/PROGRESS.md`.
- **How the results were checked.**
  - Every step had an acceptance check that was run before the step was marked done
    (`docs/PROGRESS.md`). Bug fixes started with a failing test whose output is saved.
  - CI checks every push on fresh Linux and Windows runners; the release job self-tests both
    release files.
  - Numbers in the documentation come from commands whose raw output is in `docs/evidence/`;
    where something was not run, the documents say so.
  - The owner checked the Windows UI by hand and reported the defects the tests had missed; they
    were fixed with tests.
- **Limits.** The assistant cannot see the screen unless it captures a window or the owner sends a
  screenshot, so layout problems were found by the owner. The effort estimates describe manual
  work and were not compared with the time actually spent.

## 13. Documents

| Document | Content |
|---|---|
| [`REENGINEERING_PLAN.md`](../REENGINEERING_PLAN.md) | Phases, steps, success criteria |
| [`PROGRESS.md`](../PROGRESS.md) | What was done, deviations, what was not run |
| [`governance.md`](../governance.md) | Process, backlog, estimates, schedule, risks |
| [`architecture-baseline.md`](../architecture-baseline.md) | The legacy architecture |
| [`FINDINGS.md`](../FINDINGS.md) | Defects with evidence and fixes |
| [`adr/`](../adr/README.md) | Architecture decisions |
| [`architecture.md`](../architecture.md) | The target architecture |
| [`migration_log.md`](../migration_log.md) | Package upgrades |
| [`rollback.md`](../rollback.md) | Import, backup and rollback |
| [`threat-model.md`](../threat-model.md) | Threats and their answers |
| [`evaluation.md`](../evaluation.md) | Before and after, success criteria |
| [`modernization.md`](../modernization.md) | Strategies, decision matrix, roadmap |
| [`demo_script.md`](../demo_script.md) | Live demonstration |
| [`DEFENSE_NOTES.md`](../DEFENSE_NOTES.md) | Likely questions and answers |
