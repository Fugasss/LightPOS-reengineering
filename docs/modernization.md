# Modernization options and roadmap

How LightPOS could have been modernised, why the staged re-engineering was chosen, and what comes
next. The single decisions are in `docs/adr/`; this page compares whole strategies.

## Alternatives

| | Strategy | What it means here |
|---|---|---|
| A | Keep and patch | Stay on .NET Framework 4.5/4.8 with NHibernate, fix the worst defects in place |
| B | Staged re-engineering (chosen) | Pin behaviour with tests, move to .NET 10, put rules and data behind interfaces in new layers, keep the WinForms windows as passive views |
| C | New desktop UI | B for the core, then replace all windows with WPF (MVVM) or Avalonia |
| D | Web application | Rewrite as an ASP.NET Core server with a browser client and a server database |
| E | Adopt another product | Replace LightPOS with an existing open-source or commercial point-of-sale system |

## Weighted decision matrix

The weights and the scores (1 = poor, 5 = good) are the author's assessment at the start of the
project, written down here; they are not measurements. The weighted total is the sum of weight ×
score, at most 500.

| Criterion | Weight | A | B | C | D | E |
|---|---|---|---|---|---|---|
| Fits the deadline of 2026-12-18 with low risk | 25 | 4 | 4 | 2 | 1 | 3 |
| Keeps the working parts (windows, UI library, data) | 20 | 5 | 4 | 2 | 1 | 1 |
| Testability of rules without a desktop | 15 | 1 | 5 | 5 | 5 | 2 |
| Supported platform, no vulnerable packages | 15 | 1 | 5 | 5 | 5 | 4 |
| Shows re-engineering, the goal of the course | 15 | 2 | 5 | 4 | 2 | 1 |
| Fits one offline shop terminal | 10 | 5 | 5 | 5 | 2 | 4 |
| **Weighted total** | **100** | **310** | **455** | **350** | **245** | **240** |

Row by row: A keeps everything but leaves .NET Framework, NHibernate 4 with known
vulnerabilities and untestable forms (S7, A1); C costs every window and the vendored UI library,
which the deadline did not allow; D needs a server, authentication over a network and new
hardware integration, and throws away all windows; E is no re-engineering at all and moves the
risk to data migration and licences.

B was chosen (ADR 001) and is what this repository did, phase by phase (`docs/PROGRESS.md`). It
keeps C open: Presentation and Core contain no WinForms type, so a new desktop UI would only
replace the views (`docs/architecture.md`).

## Roadmap

Ordered by value for a real shop, each step building on the current architecture.

| Step | What | Why | Builds on |
|---|---|---|---|
| 1 | Code-sign the release files | SmartScreen warns on every download now | Release job (phase 9) |
| 2 | Raise Presentation coverage and fix the remaining analyzer warnings of the legacy UI helpers | Presentation is at 75.4 %; 30 distinct warnings remain in the WinForms project (`docs/evaluation.md`) | Presenter tests, `TreatWarningsAsErrors` |
| 3 | DPI-aware layout | The 2018 layout runs DPI-unaware and looks blurred on high-DPI screens | Passive views: only view code changes |
| 4 | Discounts | The `ApplyDiscount` permission exists, but no feature uses it | `Cart`, `PriceCalculator`, `PermissionTests` |
| 5 | Sales reports and export | Sales are stored with time, lines and cashier, but there is no window to read them | `ISaleRepository.ListAsync` |
| 6 | Encrypt the data folder or use a server database | Whoever controls the Windows account controls the data (`docs/threat-model.md`) | Repositories behind Core interfaces |
| 7 | Several terminals | One shop with more than one till | A server database (step 6), the HTTP terminal pattern |
| 8 | Real card terminal | Only with a certified provider; brings PCI DSS scope | `IPaymentGateway`, idempotent `HttpPaymentGateway` |
| 9 | New desktop UI (option C) | If WinForms limits the product | Presentation layer unchanged |

```mermaid
flowchart LR
    s1["1 Code signing"] --> s2["2 Coverage and warnings"] --> s3["3 DPI-aware layout"]
    s2 --> s4["4 Discounts"] --> s5["5 Reports"]
    s5 --> s6["6 Encryption or server database"] --> s7["7 Several terminals"] --> s8["8 Real card terminal"]
    s3 --> s9["9 New desktop UI"]
```
