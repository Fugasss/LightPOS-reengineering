# Lines and complexity by project

Derived by `scripts/metrics-breakdown.ps1` from `lines.csv` and `functions.csv` of ./docs/evidence/baseline and ./docs/evidence/after. Generated EF Core migrations are listed apart.

### Baseline

| Project | Files | Lines (no designer) | Code lines (no designer) | Designer lines |
|---|---|---|---|---|
| Backend | 35 | 2049 | 1582 | 648 |
| LightBankBackend | 8 | 212 | 132 | 0 |
| LightPOS | 51 | 4194 | 3400 | 1910 |
| **Total** | 94 | 6455 | 5114 | 2558 |

### After

| Project | Files | Lines (no designer) | Code lines (no designer) | Designer lines |
|---|---|---|---|---|
| LightPOS | 54 | 4265 | 3389 | 2558 |
| src/LightPOS.Core | 20 | 1205 | 867 | 0 |
| src/LightPOS.Data | 10 | 1046 | 822 | 0 |
| src/LightPOS.Data (generated migrations) | 7 | 707 | 572 | 1028 |
| src/LightPOS.Infrastructure | 5 | 302 | 228 | 0 |
| src/LightPOS.Migrator | 1 | 92 | 78 | 0 |
| src/LightPOS.PaymentMock | 1 | 161 | 130 | 0 |
| src/LightPOS.Presentation | 6 | 932 | 701 | 0 |
| **Total** | 104 | 8710 | 6787 | 3586 |

### Functions with CCN above 10, baseline

| CCN | NLOC | Function | File |
|---|---|---|---|
| 17 | 223 | `StackBlur::Process` | `LightPOS/Controls/StackBlur/StackBlur.cs` |
| 12 | 26 | `PriceKeypadControl::GetRectangleText` | `LightPOS/Controls/PriceKeypadControl.cs` |

### Functions with CCN above 10, after

| CCN | NLOC | Function | File |
|---|---|---|---|
| 17 | 223 | `StackBlur::Process` | `LightPOS/Controls/StackBlur/StackBlur.cs` |
| 13 | 22 | `UserService::UpdateUserAsync` | `src/LightPOS.Core/Application/UserService.cs` |
| 13 | 27 | `AuthenticationService::SignInAsync` | `src/LightPOS.Core/Application/AuthenticationService.cs` |
| 12 | 26 | `PriceKeypadControl::GetRectangleText` | `LightPOS/Controls/PriceKeypadControl.cs` |
| 11 | 27 | `UserEditorPresenter::LoadAsync` | `src/LightPOS.Presentation/EditorPresenters.cs` |

