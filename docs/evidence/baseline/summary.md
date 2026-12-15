# Metrics summary

Commit `c88ced52dc8fd85652e3378824451e65096c3fb5`. Derived only from the files in this folder; tool versions in `environment.txt`.

| Metric | Value | Source |
|---|---|---|
| Application projects | Backend, LightBankBackend, LightPOS | scope.txt |
| Application .cs files | 94 | lines.csv |
| Application lines, without designer files (physical / code) | 6455 / 5114 | lines.csv |
| Application lines in designer files (physical) | 2558 | lines.csv |
| Vendored library lines (physical) | 4388 | lines.csv |
| Functions (lizard) | 320 | functions.csv |
| NLOC in functions (lizard) | 3465 | functions.csv |
| Cyclomatic complexity: mean / max | 1.85 / 17 | functions.csv |
| Functions with CCN > 10 | 2 | functions.csv |
| Duplication | Total duplicate rate: 5.16% | duplication.txt |
| Build exit code | 0 | build.log |
| Build errors / distinct warnings | 0 / 4 | build.log |
| Vulnerable package warnings (NU1901-NU1904) | 3 | vulnerable-packages.txt |
| Direct `DataManager.` calls in forms / in the whole UI project | 28 / 32 | datamanager-calls.txt |
| InspectCode exit code | 0 | inspectcode.sarif |
| InspectCode issues in application code, without designer files: error / warning / note | 0 / 78 / 174 | inspections.csv |

Warnings by code:

| Code | Count |
|---|---|
| NU1903 | 3 |
| CS0168 | 1 |

Most frequent InspectCode rules in application code, without designer files:

| Rule | Level | Count |
|---|---|---|
| MemberCanBePrivate.Global | note | 69 |
| UnusedMember.Global | note | 42 |
| UnusedAutoPropertyAccessor.Global | warning | 18 |
| RedundantUsingDirective | warning | 17 |
| UnusedType.Global | note | 15 |
| ClassWithVirtualMembersNeverInherited.Global | note | 13 |
| UnusedParameter.Global | note | 9 |
| MemberCanBeProtected.Global | note | 9 |
| InconsistentNaming | warning | 8 |
| UnusedMember.Local | warning | 8 |

Files with the highest churn (all commits up to `v0-legacy-baseline`):

| File | Commits | Lines changed |
|---|---|---|
| `Backend/Translation/Translation-EN.Designer.cs` | 30 | 1370 |
| `Backend/Data/DataManager.cs` | 29 | 1055 |
| `LightPOS/Forms/Users/UserLoginForm.cs` | 39 | 935 |
| `LightPOS/Controls/NickCustomTabControl.cs` | 8 | 752 |
| `Backend/Translation/Translation.Designer.cs` | 3 | 650 |
