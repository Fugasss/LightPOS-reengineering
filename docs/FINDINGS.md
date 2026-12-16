# Findings

Every hypothesis of the plan (section 3) and every finding discovered later, with its status and evidence.
Status values: **confirmed**, **confirmed (code)** when shown by reading or searching the code but not
executed, **changed** when the defect exists but differs from the hypothesis, **rejected**.

Phase 1 tests were in `tests/LightPOS.Legacy.Tests/`. The tests named `Legacy_*` and the classes `AuditTests`,
`CatalogTests`, `PermissionTests`, `PriceTests`, `SaleTests`, `SecurityTests`, `SessionWrapperTests`,
`UserRemovalTests` and `UserTests` ran against the legacy backend and were removed with it in phase 6
(last at commit `faa8fab`; their run is `docs/evidence/phase1/characterisation-tests.txt`). The tests
of the fixes are named in the last column. The phase 1 tests ran with
`dotnet test --project tests/LightPOS.Legacy.Tests -c Release` (54 tests, all pass:
`docs/evidence/phase1/characterisation-tests.txt`). Code searches are in
`docs/evidence/phase1/code-searches.txt`. Tests named `Legacy_*` pin defective behaviour; the phase
that fixes a finding replaces its test with one that expects the correct behaviour.

## Functional defects

| ID | Finding | Status | Evidence | Planned fix | Test |
|---|---|---|---|---|---|
| F1 | Cash payment always returns `Canceled`, so no sale can be completed | **fixed** (phase 6) | `MoneyCurrencyImpl.RequestTransaction` returns `Canceled` after the window closes; `MoneyCurrencyForm` has no input field and no button, so a cashier cannot even enter an amount | Phase 5.1 | `FormTests.Legacy_CashPayment_IsAlwaysCanceled` |
| F2 | The default customer (`Id = -1`, `Sales == null`) makes saving a sale fail | **fixed by design** (phase 3, 4: a sale has no customer; the forms switch in phase 6) | `AddSale` throws `NullReferenceException`; nothing is stored. Also in `tests/fixtures/legacy/POS.log` | Phase 4.5 | `SaleTests.Legacy_DefaultCustomer_IsANewObjectWithoutSales`, `SaleTests.Legacy_SaleWithDefaultCustomer_ThrowsNullReference` |
| F3 | Price `1,50` is accepted and stored as `150` | **fixed** (phase 6) | Driving `ModifyProductForm`: the warning icon stays hidden, the stored unit price is 150. Validation replaces the comma; saving uses `NumberStyles.Currency`, which reads it as a thousands separator | Phase 3.2, 6.2.1 | `FormTests.Legacy_ProductForm_StoresPriceWithCommaAsHundredfold_AndLogsAnEmptyName` |
| F4 | A product without a category costs `1` | confirmed | `?? 1m` applies to the whole product expression; price and unit price are both 1 | Phase 3.2 | `PriceTests.Legacy_ProductWithoutCategory_CostsOne`, `PriceTests.Legacy_ProductWithoutCategory_UnitPriceIsOne` |
| F5 | The "delete user" menu item never appears | **fixed** (phase 6) | An administrator who opens another user (`new ModifyUserForm(ModifyUser).WithUser(other)`, the path of `ManagementForm`) gets no "Delete user" item: the constructor tests `BaseUser` before `WithUser` sets it | Phase 6.2.6 | `FormTests.Legacy_UserForm_NeverOffersToDeleteAnotherUser` |
| F6 | The audit log stores an empty or wrong name | **fixed** (phase 6) | Saving a new product logs `CreateProduct` with an empty description: the background thread reads the name box after the form cleared it. It is a race; the test observed the empty name on every run | Phase 6.3 | same test as F3 |
| F7 | Disposing controls while enumerating `Controls` skips items | **fixed** (phase 6: `UserPanel` disposes from the end; the pattern test stays) | The exact pattern disposes 3 of 6 child controls; the other 3 are removed by `Clear()` but never disposed | Phase 6.3 | `FormTests.Legacy_DisposingControlsWhileEnumerating_SkipsHalfOfThem` |
| F8 | A duplicate barcode only shows a warning; the database then fails on a background thread | **fixed** (phase 3 service, phase 6 window) | The database rejects a duplicate barcode (executed). `MetroButton1_Click` saves without looking at the warning icon (code search); the exception is then thrown on a hand-made thread, which ends the process. That last part is not executed, because it would end the test process too | Phase 3.4, 6.3 | `CatalogTests.Legacy_DuplicateBarcode_IsRejectedByTheDatabase` |
| F9 | **New.** A sale fails even before F2: the logged-in user comes from `GetUsers()`, and `CreateSale` initialises its detached lazy `Sales` collection | confirmed | `HibernateException: collection is not associated with any session`; nothing is stored. Also in the fixture log | Phase 4.6 | `SaleTests.Legacy_SaleForUserAfterLogin_FailsOnTheLazySalesCollection` |
| F10 | **New.** `GetProduct(barcode)` does not fetch the category, so pricing the result throws | confirmed | `LazyInitializationException` | Phase 4.2 | `CatalogTests.Legacy_GetProductByBarcode_CannotBePricedAfterwards` |
| F11 | **New.** The point of sale groups products by category and reads `Key.Name`, so a product without category throws `NullReferenceException` | **fixed** (phase 6: own group) | `FrontendExtensions.LoadProducts` (code search). It runs on a hand-made thread, so the exception would end the process; not executed for the same reason as F8. The legacy fixture contains such a product | Phase 6.2.2 | none yet; a presenter test in phase 6 |
| F12 | **New.** `DataManager.AddProduct` cannot save a product without a category | confirmed | It saves `p.Category` first and throws for `null` | Phase 4.2 | `CatalogTests.Legacy_AddProductWithoutCategory_Throws` |

## Data model

| ID | Finding | Status | Evidence | Planned fix | Test |
|---|---|---|---|---|---|
| D1 | A sale has no date | confirmed | `Sales` has no date column | Phase 3.3, 4.1 | `SaleTests.Legacy_Sale_HasNoDateColumn` |
| D2 | Selling a product again moves it from the previous sale | confirmed | `Products.Sale_id` points at the second sale; the first has no products left | Phase 3.3, 4.1 | `SaleTests.Legacy_SellingAProductAgain_MovesItFromThePreviousSale` |
| D3 | The quantity sold is stored on the product, no price snapshot per line | changed | The quantity sold is **not stored at all**: `Products.Quantity` stays 0 after the sale and `Sales` has no quantity. No price snapshot exists either | Phase 3.3, 4.1 | `SaleTests.Legacy_QuantitySold_IsNotStoredAnywhere`, `SaleTests.SaleWithWorkarounds_StoresTotalsUnrounded` |
| D4 | Deleting a user cascades to their sales and audit records | changed | For a user **with** sales the delete fails with `FOREIGN KEY constraint failed` and changes nothing. For a user without sales the user and their audit records are deleted | Phase 3.4, 4.1 (deactivate instead of delete) | `UserRemovalTests.Legacy_RemoveUserWithSales_FailsOnAForeignKey`, `UserRemovalTests.Legacy_RemoveUserWithoutSales_DeletesTheirAuditRecords` |

## Security

| ID | Finding | Status | Evidence | Planned fix | Test |
|---|---|---|---|---|---|
| S1 | `nh.config` is read with `BinaryFormatter` and trusted | **fixed** (phase 2.1) | The file in the working directory is a `BinaryFormatter` stream; when it exists, it decides which database is opened, whatever file the application asks for. No code-execution payload was built | Phase 2.1 | `SecurityTests.Configuration_IsNotCachedInTheWorkingDirectory`, `SecurityTests.PlantedNhConfig_IsIgnored_AndTheRequestedDatabaseIsOpened` (failing before the fix: `docs/evidence/phase2/s1-failing-tests.txt`); since phase 7 `ArchitectureTests.Application_LoadsNoPluginsAndUsesNoBinaryFormatter` (the phase 2 tests went with the legacy backend in phase 6) |
| S2 | MEF loads payment plug-ins from every assembly in the current directory | **fixed** (phase 2.2) | A test assembly dropped into the working directory is loaded and its `Init()` runs (`AbstractCurrency` has `[InheritedExport]`) | Phase 2.2 | `SecurityTests.PaymentPluginInTheWorkingDirectory_IsNotLoaded`; before the fix `Legacy_PaymentPlugins_AreLoadedAndRunFromTheWorkingDirectory` (phase 1); since phase 7 `ArchitectureTests.Application_LoadsNoPluginsAndUsesNoBinaryFormatter` |
| S3 | `DoSale`, `ApplyDiscount` and `PrintReceipt` are never checked | **fixed** (phase 3.4 services, phase 7.5 tests) | No call of `CanDoSale`, `CanApplyDiscounts`, `CanPrintReceipts` or `HasPermission` with these flags outside `User.cs` | Phase 3.4, 7.5 | `PermissionTests`: each of 13 service operations is allowed with only its permission, refused with all the others (nothing stored, charged or printed) and refused when signed out. `ApplyDiscount` guards no operation, because no discount feature exists; a test shows that it alone allows nothing |
| S4 | One round of salted SHA-256, compared with `string.Equals` | **fixed** (phase 6: PBKDF2, 600,000 iterations, constant-time comparison; legacy hashes replaced at the next sign-in) | Hash equals `SHA256(salt + password)` as hex; comparison by `string.Equals` (code search) | Phase 6 (moved from 7.1) | `UserTests.Legacy_PasswordHash_IsOneRoundOfSha256OverSaltAndPassword` (legacy), `Pbkdf2PasswordHasherTests`, `LegacyImporterTests.ImportedUser_SignsInWithTheLegacyPassword_AndGetsAPbkdf2Hash` |
| S5 | Login attempts are not limited | **fixed** (phase 7.3: stored, doubling wait after three failures, up to 15 minutes) | `SecureUserLoginForm` calls `CheckPassword` with no counter, delay or lockout | Phase 7.3 | `AuthenticationServiceTests.SignIn_AfterThreeFailures_WaitsBeforeTheNextAttempt`, `SignIn_EachFurtherFailure_DoublesTheWait_UpToTheMaximum`, `SignIn_UnknownName_IsSlowedDownTheSameWay`, `ConfirmPassword_CountsTowardsTheSameLimit`, `SignInThrottleTests.TheWait_SurvivesARestartOfTheApplication` |
| S6 | Creating, changing and deleting users and completing sales are not audited | **fixed** (phase 3.4; phase 7 adds blocked sign-ins) | `LogAction` is called only for login, log-out, categories and products. `AddUser`, `RemoveUser` and `AddSale` have no audit call | Phase 3.4 | `UserServiceTests` (create, modify, deactivate), `SaleServiceTests` (sales), `AuthenticationServiceTests` (sign-in, failure, blocked), `CatalogServiceTests` |
| S7 | Outdated packages with known vulnerabilities | **fixed** (phase 2.3 and 2.5) | NuGet audit: Newtonsoft.Json 11.0.2 (GHSA-5crp-9r3c-p9vr, high) and NHibernate 4.1.1 (GHSA-fg4q-ccq8-3r5q, high); also NHibernate 4.0.0 in `LightBankBackend`. Phase 2.3 removed Newtonsoft.Json and `LightBankBackend` with the dead code | Phase 2.3, 2.5 | `docs/evidence/baseline/vulnerable-packages.txt` |
| S8 | **New (phase 7).** A user with only `CreateUser` could create a user with every permission, and a user with only `ModifyUser` could grant every permission to anyone, themselves included; the user editor hid the own-permission boxes, but the service accepted the change | **fixed** (phase 7.5) | Three tests failed before the fix with `Expected: PermissionDenied, Actual: null` (`docs/evidence/phase7/s8-failing-tests.txt`) | Phase 7.5 | `PermissionTests.CreateUser_CannotGrantPermissionsTheActorLacks`, `UpdateUser_CannotGrantPermissionsTheActorLacks`, `UpdateUser_CannotChangeTheActorsOwnPermissions` |

## Architecture and code smells

| ID | Finding | Status | Evidence | Planned fix | Test |
|---|---|---|---|---|---|
| A1 | No UI pattern | confirmed | `ModifyProductForm` alone validates, parses prices, saves, audits and navigates (F3, F6, F8) | Phase 6 | architecture tests in phase 6.7 |
| A2 | Static `DataManager`, `SettingsManager`, `GlobalStorage`; forms call `DataManager` directly | confirmed | 28 calls in `Forms/`, 32 in the whole UI project (`docs/evidence/baseline/datamanager-calls.txt`) | Phases 3, 4, 6 | architecture tests in phase 6.7 |
| A3 | `SessionTransactionWrapper.Dispose` commits after a failure and disposes the shared session factory | **fixed in the new data layer** (phase 2.5: the factory stays open; phase 4.2: `EfUnitOfWork` rolls back on failure; the legacy wrapper goes with `Backend` in phase 6) | A category saved in a block that throws is committed; the shared factory is closed after the first call and still used afterwards | Phase 4.2 | `SessionWrapperTests.Legacy_SessionWrapper_CommitsWhenTheBlockThrows`, `SessionWrapperTests.SharedSessionFactory_StaysOpenAfterUse` (failing before the fix: `docs/evidence/phase2/a3-failing-test.txt`), `RepositoryTests.FailedUnitOfWork_RollsBackEverythingAndTheNextOneWorks`, `RepositoryTests.UnitOfWork_DisposedWithoutCommit_LeavesNothing` |
| A4 | The backend references WinForms, `System.Drawing` and UI libraries | confirmed | `Backend.csproj` references `System.Windows.Forms`, `System.Drawing` and `Transitions`; the reference to `ModernUIDoneRight` was replaced by a project reference in phase 0 | Phase 3.1 | none |
| A5 | Windows run on hand-made threads with their own message loops | **fixed** (phase 6: one message loop, modal dialogs) | 4 `new Thread(` and 8 `Application.Run(` calls, 7 of them outside `Program.Main` (code search) | Phase 6.4 | none |
| A6 | Dead code | **fixed** (phase 2.3) | `MioReaderWrapper` and `Money` are never used outside their own files; `GeneralSettings` is an empty holder; `LightBankBackend` is referenced by no project and does not compile | Phase 2.3 | none |
| A7 | Swallowed exceptions | confirmed | 5 empty `catch` blocks (`DataManager`, `SessionExtensions`, 3 in `MioReaderWrapper`) and 3 more that swallow any exception and return a default (`Extensions`, `NickCustomTabControl`, `GraphicsExtensions`) | Phases 2.3, 4, 6.5 | none |

## Fixed in phase 6

The tests of F1, F3, F5, F6, F8 and F11 in the UI are in `tests/LightPOS.UnitTests/Presentation/PresenterTests.cs` (cash validation and change, comma price, delete offered once the user is known, audit name, duplicate barcode on the barcode field, product without category in its own group); the window smoke test and `CashWindow_HasAnInputAndAConfirmButton` are in `tests/LightPOS.Legacy.Tests/FormTests.cs`.

## Observations

- The stored sale total is not rounded (`5.1210` in the fixture, `6.7527` in `SaleTests.SaleWithWorkarounds_StoresTotalsUnrounded`). The domain rules of the plan round each line to two decimals (phase 3.3).
- `ModifyProducts` or `RemoveProducts` alone does not open the management window (`PermissionTests.Legacy_ModifyOrRemoveProductsAlone_DoesNotOpenManagement`).
