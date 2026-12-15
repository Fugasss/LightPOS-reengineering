# Project governance

Status: agreed with the owner on 2026-12-16. Deadline: **2026-12-18**.
Written in phase 0, before any change to the application code.

## 1. Problem

LightPOS is a WinForms point-of-sale application written in 2017 and 2018 and left unfinished.
At the baseline (`v0-legacy-baseline`) it targets .NET Framework 4.5, references its UI library through a path outside the repository, and has no tests, CI or releases.
Reading the code suggests that no sale can be completed (F1, F2), that prices can be stored wrongly (F3, F4), and that passwords, configuration and plug-in loading are unsafe (S1 to S7).
These are hypotheses until phase 1 confirms or rejects them.

Size of the code to re-engineer (`docs/evidence/governance/code-size.txt`):

| Project | `.cs` files | Lines outside designer files | Designer lines |
|---|---|---|---|
| `Backend` | 36 | 2019 | 648 |
| `LightBankBackend` | 9 | 209 | 0 |
| `LightPOS` | 52 | 4163 | 1899 |

The application project has 11 forms and 32 occurrences of `DataManager.`.

## 2. Stakeholders

| Stakeholder | Interest | Influence | Involvement |
|---|---|---|---|
| Course instructor and assessors (SFT7303) | Sound process, evidence, report, defence | High | Final assessment |
| Owner and developer | A working, defensible result in time | High | Decides, reviews and merges every pull request, does the manual Windows checks |
| Claude Code (AI assistant) | n/a | None on decisions | Proposes and implements changes under the working rules, never merges |
| Cashier (simulated end user) | Fast, correct sales | Low (represented by the success criteria) | Personas in the manual checklists |
| Shop administrator (simulated) | User and catalogue management, audit trail | Low | As above |
| NickAc, upstream author | Licence terms (MIT) are respected | Low | Credited; upstream is read-only |

Influence and interest. Positions are qualitative and follow the table above.

```mermaid
quadrantChart
    title Stakeholders by influence and interest
    x-axis Low interest --> High interest
    y-axis Low influence --> High influence
    quadrant-1 Manage closely
    quadrant-2 Keep satisfied
    quadrant-3 Monitor
    quadrant-4 Keep informed
    Assessors: [0.75, 0.9]
    Owner: [0.92, 0.82]
    AI assistant: [0.55, 0.1]
    Cashier: [0.7, 0.22]
    Administrator: [0.62, 0.3]
    Upstream author: [0.2, 0.2]
```

## 3. Objectives

The success criteria SC1 to SC8 in the plan, section 1, are the objectives. In short:
build with one command, complete and store a cash and a mock card sale, fix every confirmed defect with a regression test, no known vulnerable packages, at least 85 % line coverage of `Core`, `Data` and `Presentation`, no data access from forms, a safe legacy database migration with rollback, and an automatic release on every product merge.

## 4. Constraints

- One developer with an AI assistant; the deadline is 2026-12-18, two days after the start of phase 0.
- The desktop UI runs only on Windows; manual UI checks need the owner.
- Only free and permissively licensed dependencies without asking (MIT, Apache 2.0, BSD).
- Free tier of GitHub Actions; no paid services, no code-signing certificate.
- Upstream history and licence must be preserved; nothing is pushed upstream.

## 5. SDLC comparison and choice

| Model | Fit for this project | Main problem here |
|---|---|---|
| Waterfall | Clear phases and documents, easy to assess | Findings are unconfirmed; requirements of a legacy system are discovered while working, so late surprises are likely |
| V-model | Every phase has a matching test level | Same rigidity as waterfall; heavy for one person |
| Scrum | Short feedback loops | Roles, ceremonies and a team are assumed; a sprint goal fits poorly with a fixed technical sequence |
| Kanban | Low overhead, continuous flow | No natural milestones for assessment |
| **Staged incremental with phase gates** (chosen) | Fixed order of risk-reducing phases, each ending in a reviewed pull request with an acceptance check; Kanban-style flow inside a phase | Needs discipline to keep each step small and buildable |

Reasons for the choice:

1. Legacy re-engineering needs a safety net before change (phase 1 before phase 2), which a fixed phase order enforces.
2. Every phase leaves a working, released or releasable application, so a time cut still leaves value (see the cut order in the plan, section 7).
3. A pull request per phase is a natural review and assessment point for a one-person team.
4. Inside a phase, steps flow one at a time with a commit each, which keeps changes reviewable.

How a phase runs:

```mermaid
flowchart LR
    A[Next unchecked step<br/>in PROGRESS.md] --> B[Implement one step]
    B --> C{Builds, starts,<br/>check passes?}
    C -- no --> B
    C -- yes --> D[Commit with PROGRESS.md<br/>and CHANGELOG.md]
    D --> E{Last step<br/>of the phase?}
    E -- no --> A
    E -- yes --> F[Full gate]
    F --> G[Pull request]
    G --> H{Owner review}
    H -- changes --> B
    H -- merge --> I[Next phase]
```

Phase order and dependencies:

```mermaid
flowchart LR
    P0[0 Set-up and baseline] --> P1[1 Safety net]
    P1 --> P2[2 .NET 10 upgrade]
    P2 --> P3[3 Core]
    P3 --> P4[4 Data and migration]
    P3 --> P5[5 Payments]
    P4 --> P5
    P5 --> P6[6 MVP]
    P6 --> P7[7 Security]
    P5 --> P8[8 Containers]
    P7 --> P9[9 CI and releases]
    P8 --> P9
    P9 --> P10[10 Evaluation]
```

## 6. Scope

In scope: phases 0 to 10 of the plan.
Out of scope ("won't do in this project"): fiscal compliance, real payments, real card data, barcode or card-reader hardware, stock keeping, refunds, discounts, multi-terminal use, translation into other languages, a WPF or web client.

## 7. Prioritised backlog

MoSCoW priority. "Must" items are never cut.

| # | Item | Phase | Priority | Success criterion |
|---|---|---|---|---|
| 1 | Reproducible legacy build and baseline evidence | 0 | Must | SC1 |
| 2 | Characterisation tests, confirmed findings | 1 | Must | SC3 |
| 3 | Remove `BinaryFormatter` and MEF directory scan | 2 | Must | SC4 |
| 4 | .NET 10, current packages, no vulnerable packages | 2 | Must | SC4 |
| 5 | Domain core with price parser and calculator | 3 | Must | SC3, SC5 |
| 6 | EF Core data layer, legacy import, rollback | 4 | Must | SC7 |
| 7 | Cash payment and stored sale | 5 | Must | SC2 |
| 8 | Mock card payment, in-process simulator | 5 | Must | SC2 |
| 9 | MVP for product editor, point of sale, payment | 6 | Must | SC6 |
| 10 | Password hashing, login throttling, permission checks | 7 | Must | SC3 |
| 11 | CI with Linux and Windows jobs and coverage gate | 9 | Must | SC1, SC5 |
| 12 | Release with portable `.exe` and ZIP | 9 | Must | SC8 |
| 13 | Evaluation, report, presentation | 10 | Must | all |
| 14 | MVP for category, login and user windows | 6 | Should | SC6 |
| 15 | Payment mock as HTTP service, containers | 5, 8 | Should | SC2 |
| 16 | MVP for main menu and management | 6 | Could | SC6 |
| 17 | HTTP gateway inside the desktop application | 5 | Could | SC2 |
| 18 | Splitting large custom controls | 6 | Could | none |
| 19 | Out-of-scope items of section 6 | n/a | Won't | none |

```mermaid
pie showData
    title Backlog items by MoSCoW priority
    "Must" : 13
    "Should" : 2
    "Could" : 3
    "Won't" : 1
```

## 8. Effort estimates

Three-point estimates in hours of focused work for a developer working **without** an AI assistant, including review and manual checks. They size the work and show where the uncertainty is. The owner did not adopt them as a schedule: the implementation is done by the AI assistant in a supervised automatic mode, and the deadline is fixed (section 9).
Expected value with the PERT formula `(O + 4M + P) / 6`. The "Actual" column records elapsed time from the first to the last commit of each phase, taken from `git log`, when the phase is merged. It is not comparable one to one with the estimates, because the work is mostly done by the assistant.

| Phase | Optimistic | Most likely | Pessimistic | Expected | Actual |
|---|---|---|---|---|---|
| 0 Set-up and baseline | 6 | 10 | 18 | 10.7 | |
| 1 Safety net | 8 | 12 | 20 | 12.7 | |
| 2 Platform and library upgrade | 12 | 20 | 36 | 21.3 | |
| 3 Core | 10 | 16 | 26 | 16.7 | |
| 4 Data layer and migration | 14 | 22 | 36 | 23.0 | |
| 5 Payments and receipts | 10 | 14 | 22 | 14.7 | |
| 6 MVP | 18 | 28 | 44 | 29.0 | |
| 7 Security hardening | 6 | 10 | 16 | 10.3 | |
| 8 Containers | 5 | 8 | 14 | 8.5 | |
| 9 CI and releases | 6 | 10 | 18 | 10.7 | |
| 10 Evaluation and documentation | 12 | 18 | 28 | 18.7 | |
| **Total** | **107** | **168** | **278** | **176.3** | |

Phases 2 and 6 carry the widest ranges: the UI library on .NET 10 and the designer behaviour of the forms are the largest unknowns.

```mermaid
xychart-beta
    title "Expected effort per phase (hours, PERT)"
    x-axis ["P0", "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8", "P9", "P10"]
    y-axis "Hours" 0 --> 45
    bar [10.7, 12.7, 21.3, 16.7, 23.0, 14.7, 29.0, 10.3, 8.5, 10.7, 18.7]
    line [18, 20, 36, 26, 36, 22, 44, 16, 14, 18, 28]
```

Bars are the expected values, the line is the pessimistic estimate.

## 9. Schedule

Deadline: **2026-12-18**, set by the owner. The expected effort of section 8 does not fit into two days of manual work; the owner decided that the assistant implements the plan in a supervised automatic mode. This is a target, not a promise: if the time runs out, the cut order of risk R5 applies, and the gap is reported in `docs/evaluation.md`.

| Day | Date | Target |
|---|---|---|
| 1 | 2026-12-16 | Phases 0 to 3 |
| 2 | 2026-12-17 | Phases 4 to 7 |
| 3 | 2026-12-18 | Phases 8 to 10, final release |

```mermaid
gantt
    title Schedule up to the deadline
    dateFormat YYYY-MM-DD
    axisFormat %d %b
    section Day 1
    0 Set-up and baseline      :p0, 2026-12-16, 1d
    1 Safety net               :p1, 2026-12-16, 1d
    2 .NET 10 upgrade          :p2, 2026-12-16, 1d
    3 Core                     :p3, 2026-12-16, 1d
    section Day 2
    4 Data and migration       :p4, 2026-12-17, 1d
    5 Payments                 :p5, 2026-12-17, 1d
    6 MVP                      :p6, 2026-12-17, 1d
    7 Security                 :p7, 2026-12-17, 1d
    section Day 3
    8 Containers               :p8, 2026-12-18, 1d
    9 CI and releases          :p9, 2026-12-18, 1d
    10 Evaluation              :p10, 2026-12-18, 1d
    Deadline                   :milestone, 2026-12-18, 0d
```

Owner actions on the critical path: merging each phase pull request, the login screen screenshot (phase 0), the manual window checklists (phases 2 and 6), and starting the released files (phase 9). Waiting for one of them must not stop the work, so the next phase branch starts from the previous phase branch while its pull request is open, and is rebased onto `master` after the merge.

Milestones (independent of the dates):

| Milestone | Reached when |
|---|---|
| M0 Baseline | Phase 0 merged |
| M1 Findings confirmed | Phase 1 merged |
| M2 Modern platform | Phase 2 merged |
| M3 A sale can be completed | Phase 5 merged |
| M4 Clean architecture | Phase 6 merged |
| M5 First automatic release | Phase 9 merged |
| M6 Ready to defend | Phase 10 merged |

## 10. Responsibilities

| Activity | Owner | AI assistant |
|---|---|---|
| Scope, priorities, deadline | Decides | Proposes |
| Code, tests, scripts | Reviews | Writes |
| Manual checks in the Windows UI | Performs | Writes the checklist |
| Repository settings, secrets, branch protection | Performs | Asks |
| Merging pull requests | Performs | Never |
| Report and defence | Writes and confirms | Drafts from recorded facts |

## 11. Change control

1. A change to scope, order or a decision is proposed with its reason, recorded in `PROGRESS.md` and applied only after the owner agrees.
2. New ideas go to the backlog, not into the current phase.
3. Every change reaches `master` through a pull request per phase; the owner merges.
4. Architecture decisions are recorded as ADRs.
5. Every user-visible change is listed in `CHANGELOG.md`; key changes are summarised in `README.md`.

```mermaid
flowchart LR
    A[Change proposed<br/>with reason] --> B[Recorded in PROGRESS.md]
    B --> C{Owner agrees?}
    C -- no --> D[Backlog or dropped]
    C -- yes --> E[Plan or ADR updated]
    E --> F[Implemented in the<br/>current or a later phase]
    F --> G[CHANGELOG.md and README.md]
```

## 12. Communication

| What | Channel | When |
|---|---|---|
| Progress and next step | `PROGRESS.md`, chat at the start and end of each session | Every session |
| Questions that block work | Chat, a short numbered question | When they arise |
| Review | GitHub pull request per phase | End of each phase |
| Defects found later | GitHub issues in the fork | When found |
| Results for the course | Report, presentation, defence | Phase 10 |

## 13. Risk register

Probability and impact: L(ow), M(edium), H(igh).

```mermaid
quadrantChart
    title Risks by probability and impact
    x-axis Low probability --> High probability
    y-axis Low impact --> High impact
    quadrant-1 Act now
    quadrant-2 Prepare a response
    quadrant-3 Accept
    quadrant-4 Monitor
    R1 closed: [0.45, 0.8]
    R2: [0.5, 0.88]
    R3: [0.45, 0.5]
    R4: [0.55, 0.45]
    R5: [0.85, 0.9]
    R6: [0.15, 0.85]
    R7: [0.5, 0.55]
    R8: [0.6, 0.82]
    R9: [0.2, 0.5]
```

L, M and H map to 0.2, 0.5 and 0.8 on both axes, with small offsets so that the labels do not overlap.

| ID | Risk | P | I | Response | Trigger |
|---|---|---|---|---|---|
| R1 | Legacy solution does not build (closed 2026-12-16: builds since phase 0 step 8) | M | H | Stop after two sessions, report options; no rewrite without a baseline | Step 0.8 not done after two sessions |
| R2 | Vendored UI library does not work on .NET 10 | M | H | Fix in `external/` in separate commits; replace single controls only as a last resort | Phase 2 step 6 |
| R3 | Designer breaks forms | M | M | Keep `InitializeComponent` untouched; check designer after each form | Phase 6 |
| R4 | Scope grows | M | M | Backlog, change control | Any new idea |
| R5 | Not enough time | H | H | Cut order: custom controls, HTTP gateway in the app, menu and management MVP. Never cut tests, migration safety, CI, evaluation | Actual effort exceeds the expected value by 25 % |
| R6 | Legacy data lost during migration | L | H | Verified backup, import into a new file, switch only on success, rollback drill | Phase 4 |
| R7 | Owner unavailable for manual checks | M | M | Batch manual checklists at the end of a phase | Checklist pending more than three days |
| R8 | AI assistant produces plausible but wrong code or evidence | M | H | Tests first, every number from a saved command output, owner review of every pull request | Any unverified claim |
| R9 | Free CI minutes or runner images change | L | M | Keep the build runnable locally with documented commands | CI failure not caused by the code |
