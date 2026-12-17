# Demonstration script

A live demonstration of 3 to 5 minutes: first the legacy behaviour, then a full sale in the
current release. Card payments and receipts are MOCKS; say so when they appear.

## Preparation (before the talk, about 10 minutes)

Windows 10 or 11 with the .NET 10 SDK and the GitHub CLI.

1. The legacy application. The baseline itself (`v0-legacy-baseline`) needs .NET Framework 4.5
   build tools; commit `51ccabe` is the same application on .NET 10, the last one before the windows
   were rebuilt, so it still shows F1 and F3:

   ```powershell
   git worktree add ..\lightpos-legacy 51ccabe
   dotnet build ..\lightpos-legacy\LightPOS\LightPOS.csproj -c Release
   New-Item -ItemType Directory C:\demo\legacy | Out-Null
   ```

   Start it once in its own data folder, create the administrator `admin` and close it. It keeps
   its data in `POS.db` in the working directory:

   ```powershell
   Start-Process ..\lightpos-legacy\LightPOS\bin\Release\net10.0-windows\LightPOS.exe -WorkingDirectory C:\demo\legacy
   ```

2. The latest release, in its own data folder so that the demo starts empty. Use the latest one,
   not `v2.0.45`: that first release bundles a .NET runtime with known vulnerabilities (S9).
   Below, `<version>` stands for its version, as in the file names of the release:

   ```powershell
   gh release download --repo Fugasss/LightPOS-reengineering --dir C:\demo\release --pattern "*.exe" --pattern SHA256SUMS.txt
   ```

3. Have both windows ready to start; close everything else.

## Script

| Time | Show | Say |
|---|---|---|
| 0:00 | The README on GitHub | "LightPOS, a point-of-sale application from 2018. No tests, no build without hand work, and, as we will see, no completed sale." |
| 0:20 | Legacy: sign in as `admin`, Management, add a category `Drinks` with 23 %, then a product `Water`, barcode `5601`, price `1,50` | "The price field accepts a comma." |
| 0:50 | Point of sale: the price of Water is a hundred times too high | "F3: the form validated `1,50` but saved the raw text; the invariant culture read the comma as a thousands separator, so 1,50 became 150." |
| 1:10 | Add it to the cart, Perform Sale, Money: only a keypad, nothing completes the sale | "F1: the cash payment always returned Canceled. No sale could ever be completed." |
| 1:30 | Close the legacy application. Show `SHA256SUMS.txt` and `(Get-FileHash .\LightPOS-<version>-win-x64.exe -Algorithm SHA256).Hash` | "The release is built and tested by CI on every merge: a portable `.exe` and a ZIP, with checksums." |
| 1:50 | `C:\demo\release\LightPOS-<version>-win-x64.exe --Database:Path=C:\demo\release\LightPOS.db`: the first-run window | "The first start asks for an administrator; passwords need 15 characters." |
| 2:10 | Create the administrator; the login window shows the version in its title; sign in, add `Drinks` 23 % and `Water`, barcode `5601`, at `1,50` | "Same input as before. The barcode is required now: it identifies the product, and an empty one is refused with a message that names the field." |
| 2:40 | Point of sale: Water costs **1.85 EUR** with tax | "1.50 plus 23 % tax, rounded to cents." |
| 2:55 | Add two, Perform Sale, Money, type `5`: the window shows the change, OK | "The cash window now takes the amount, refuses less than the total and shows the change." |
| 3:20 | The message "Sale 1 completed. Change: 1.31 EUR" | "The sale is stored with its lines, the time and the cashier, and audited." |
| 3:30 | Optional: one more sale with Card | "Card payments go to a MOCK terminal; no money is charged." |
| 3:50 | `C:\demo\release\receipts`: the MOCK receipt | "Receipts are text files, marked as not fiscal." |
| 4:10 | GitHub Actions: the jobs of the last `master` run | "Every change runs the tests on Linux and Windows, the container tests and the security check before a release is made." |
| 4:30 | End | "From a sale that could not be completed to a tested, released application, without a rewrite." |

The amounts are those of the tests: 2 × 1.50 with 23 % tax is 3.69, and cash 5.00 gives 1.31
change (`SaleServiceTests.PayCash_StoresTheSaleWithLinesTimeCashierAndPayment`).

Run through once on 2026-12-17, driven by UI Automation on the owner's computer, with release
`v2.0.75` and the legacy build (`docs/evidence/phase10/final-check-2.0.75.txt`). Not rehearsed yet:
the owner runs through the script once on the presentation computer.

## If something goes wrong

| Problem | Fallback |
|---|---|
| SmartScreen blocks the `.exe` | "More info", "Run anyway"; or use the unpacked ZIP |
| The legacy build fails | Show the failing characterisation output in `docs/evidence/phase1/characterisation-tests.txt` instead |
| No network for GitHub | Run `LightPOS.exe --self-test` and show its exit code; show the CI screenshots in the slides |

## Cleanup

```powershell
git worktree remove ..\lightpos-legacy --force
Remove-Item -Recurse -Force C:\demo
```
