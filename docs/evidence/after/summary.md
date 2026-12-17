# Metrics summary

Commit `62946a66400e789d09c5f12cf39573e6c0501bc7`. Derived only from the files in this folder; tool versions in `environment.txt`.

| Metric | Value | Source |
|---|---|---|
| Application projects | LightPOS, src | scope.txt |
| Application .cs files | 104 | lines.csv |
| Application lines, without designer files (physical / code) | 8710 / 6787 | lines.csv |
| Application lines in designer files (physical) | 3586 | lines.csv |
| Vendored library lines (physical) | 4388 | lines.csv |
| Functions (lizard) | 474 | functions.csv |
| NLOC in functions (lizard) | 4807 | functions.csv |
| Cyclomatic complexity: mean / max | 2.08 / 17 | functions.csv |
| Functions with CCN > 10 | 5 | functions.csv |
| Duplication | Total duplicate rate: 3.65% | duplication.txt |
| Build exit code | 0 | build.log |
| Build errors / distinct warnings | 0 / 30 | build.log |
| Vulnerable package warnings (NU1901-NU1904) | 0 | vulnerable-packages.txt |
| Direct `DataManager.` calls in forms / in the whole UI project | 0 / 0 | datamanager-calls.txt |
| InspectCode exit code | 0 | inspectcode.sarif |
| InspectCode issues in application code, without designer files: error / warning / note | 0 / 179 / 217 | inspections.csv |

Warnings by code:

| Code | Count |
|---|---|
| CA1305 | 11 |
| CA1822 | 4 |
| CA1711 | 2 |
| CA1806 | 2 |
| CA1854 | 1 |
| CA1309 | 1 |
| CS0168 | 1 |
| CA2263 | 1 |
| CA1401 | 1 |
| CA1805 | 1 |
| CA1816 | 1 |
| CA1824 | 1 |
| CA1304 | 1 |
| CA1725 | 1 |
| CA1859 | 1 |

Most frequent InspectCode rules in application code, without designer files:

| Rule | Level | Count |
|---|---|---|
| MemberCanBePrivate.Global | note | 51 |
| PropertyCanBeMadeInitOnly.Global | note | 50 |
| UnusedParameter.Local | warning | 48 |
| ArrangeObjectCreationWhenTypeEvident | note | 26 |
| LocalizableElement | warning | 17 |
| UnusedMember.Global | note | 15 |
| ConvertToUsingDeclaration | note | 14 |
| UnusedParameter.Global | note | 12 |
| RedundantUsingDirective | warning | 11 |
| CA1305 | warning | 11 |

Files with the highest churn (all commits up to `HEAD`):

| File | Commits | Lines changed |
|---|---|---|
| `Backend/Data/DataManager.cs` | 32 | 1648 |
| `Backend/Translation/Translation-EN.Designer.cs` | 30 | 1370 |
| `Backend/Translation/Translation.Designer.cs` | 4 | 1298 |
| `LightPOS/Forms/Users/UserLoginForm.cs` | 43 | 1090 |
| `LightPOS/Controls/NickCustomTabControl.cs` | 10 | 772 |
