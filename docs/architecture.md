# Architecture

The architecture of LightPOS after the re-engineering. The legacy one is in
`docs/architecture-baseline.md`; the decisions behind the change are in `docs/adr/`.

## Projects and dependencies

```mermaid
flowchart TB
    subgraph windows["net10.0-windows"]
        winforms["LightPOS<br/>WinForms views, composition root"]
        ui["external/ModernUIDoneRight<br/>vendored UI library"]
    end
    subgraph neutral["net10.0, builds and tests on Linux"]
        presentation["LightPOS.Presentation<br/>presenters, view interfaces, INavigator"]
        core["LightPOS.Core<br/>domain, pricing, sales, application services"]
        data["LightPOS.Data<br/>EF Core on SQLite, migrations, legacy importer"]
        infra["LightPOS.Infrastructure<br/>clock, PBKDF2, MOCK terminals, MOCK receipts"]
        migrator["LightPOS.Migrator<br/>lightpos-migrate"]
        mock["LightPOS.PaymentMock<br/>HTTP MOCK terminal"]
    end
    winforms --> presentation --> core
    winforms --> ui
    winforms -. "composes" .-> data
    winforms -. "composes" .-> infra
    data --> core
    infra --> core
    migrator --> data
    migrator --> infra
    infra -. "HTTP, localhost" .-> mock
```

Solid arrows are code dependencies; dotted arrows from `LightPOS` are used only in the
composition root (`Composition/ServiceRegistration.cs`), never by a window.

### Dependency rules and their tests

| Rule | Enforced by |
|---|---|
| Core references only the base class library: no UI, database or HTTP package | `CoreDependencyTests.Core_ReferencesOnlyTheBaseClassLibrary` |
| Presentation references only Core | `PresentationDependencyTests.Presentation_DependsOnCoreOnly` |
| Infrastructure references Core and no UI | `CoreDependencyTests.Infrastructure_DependsOnCoreButNoUi` |
| No window or control uses Data, Infrastructure, EF Core, SQLite, HTTP or a Core application service, method bodies included | `ArchitectureTests.Windows_UseNoDataLayerHttpOrApplicationService` |
| No assembly loads plug-ins (MEF) or uses `BinaryFormatter` | `ArchitectureTests.Application_LoadsNoPluginsAndUsesNoBinaryFormatter` |
| Every service of the composition root resolves | `CompositionTests.CompositionRoot_ResolvesEveryService` |
| Core, Data and Presentation build and test on Linux | CI job `test-linux` (`LightPOS.Linux.slnf`) |

## Layers

| Layer | Holds | Does not hold |
|---|---|---|
| Views (`LightPOS/Forms`, `LightPOS/Controls`) | Controls, layout, raising events, showing what the presenter gives them | Rules, parsing of business values, data access, permission checks |
| Presentation | One presenter per window, `INavigator` for window changes, `CurrentUserSession` | WinForms types; every presenter is tested with fake views |
| Core | `Product`, `Category`, `User`, `Permissions`; `PriceParser`, `PriceCalculator`; `Cart`, `Sale`, `SaleLine`, `Payment`; the services `AuthenticationService`, `UserService`, `CatalogService`, `SaleService`; the interfaces of everything outside | Any I/O |
| Data | `LightPosDbContext`, entities, repositories, `EfUnitOfWork`, migrations, `LegacyImporter` | Rules: it stores what Core decided |
| Infrastructure | `SystemClock`, `Pbkdf2PasswordHasher`, `SimulatedPaymentGateway`, `HttpPaymentGateway`, `FileReceiptPrinter` | Rules |

Expected failures (a wrong password, a refused permission, a declined card) are `Result` values
with an `ErrorCode`, not exceptions. Permissions are checked by `Authorizer` in every service call;
the windows only hide what the service would refuse.

## Composition and windows

`Program.Main` builds a generic host, reads the settings (command line, `appsettings.json` next to
the executable, environment variables) and calls `ServiceRegistration.AddLightPos`. There is no
static mutable state and no service locator.

`WinFormsNavigator` opens every window as a modal dialog on the one UI thread. Each window gets its
own DI scope, so its repositories and its unit of work live exactly as long as the window. The
login window is the only `Application.Run` form.

## A card sale

```mermaid
sequenceDiagram
    actor Cashier
    participant POS as PointOfSaleForm
    participant P as PointOfSalePresenter
    participant N as WinFormsNavigator
    participant S as SaleService
    participant A as Authorizer
    participant G as IPaymentGateway (MOCK)
    participant R as ISaleRepository
    participant U as EfUnitOfWork
    participant RP as IReceiptPrinter (MOCK)

    Cashier->>POS: Pay
    POS->>P: PayChosen
    P->>N: ChoosePayment(total)
    N-->>P: Card
    P->>S: PayByCardAsync(cart)
    S->>A: RequireAsync(DoSale)
    A-->>S: cashier
    S->>G: ChargeAsync(amount, currency, idempotency key)
    G-->>S: Approved, reference
    S->>R: AddAsync(sale with lines, UTC time, cashier, payment)
    S->>U: audit CompleteSale, SaveChangesAsync (one transaction)
    S-->>P: Result.Success(sale)
    P->>S: PrintReceiptAsync(sale)
    S->>A: RequireAsync(PrintReceipt)
    S->>RP: PrintAsync(sale)
    P->>N: ShowMessage("Sale <id> completed. Card reference: <ref>")
    P->>POS: ShowCart(empty)
```

A cash sale differs only at the start: the navigator opens the cash window, whose presenter parses
the amount with `PriceParser`, refuses less than the total and shows the change, and
`SaleService.PayCashAsync` stores the sale without calling a terminal. A declined or failed card
payment returns a `Result` failure before anything is stored, and the cart stays as it was.

After a timeout, `HttpPaymentGateway` asks the terminal for the status of the same idempotency key
instead of charging again.

## Data

```mermaid
erDiagram
    Users ||--o{ Sales : "sells (restrict)"
    Users ||--o{ AuditEntries : "acts (restrict)"
    Categories ||--o{ Products : "groups (restrict)"
    Sales ||--|{ SaleLines : "has"
    Users ||--o{ LegacySales : "sold before the migration"

    Users {
        int Id
        string UserName "unique, NOCASE"
        string PasswordHash "pbkdf2-sha256 or legacy-sha256"
        int Permissions
        bool IsActive
    }
    Products {
        int Id
        string Barcode "unique"
        string Name
        long UnitPriceCents "above 0"
        int CategoryId "nullable"
    }
    Categories {
        int Id
        string Name
        int TaxRateBasisPoints "0 to 9999"
    }
    Sales {
        int Id
        long CreatedAtUtcMs
        int CashierId
        string CashierName
        int PaymentMethod
        long TotalCents
    }
    SaleLines {
        int SaleId
        string ProductName "snapshot"
        long UnitPriceCents "snapshot"
        int TaxRateBasisPoints "snapshot"
        int Quantity
        long LineTotalCents
    }
    AuditEntries {
        long TimestampUtcMs
        int UserId "nullable"
        string Action
        string Description
    }
    SignInAttempts {
        string UserNameKey "key"
        int Failures
        long BlockedUntilUtcMs
    }
```

Money is stored in integer cents, tax rates in basis points and times as UTC Unix milliseconds
(ADR 004). A sale line keeps a copy of the product name and price, so later price changes do not
change old sales. Users are deactivated, never deleted. The schema is created and upgraded only by
the EF Core migrations `InitialSchema`, `LegacyImport` and `SignInThrottle`.

## Deployment

| Part | Where it runs |
|---|---|
| `LightPOS.exe` | Windows 10 or 11, self-contained, as one file or a folder (GitHub Release) |
| Database, receipts, logs | `%LOCALAPPDATA%\LightPOS\` |
| `LightPOS.PaymentMock` | Optional; in-process simulator by default, or the container of `docker-compose.yml` on `127.0.0.1:8080` |
| `lightpos-migrate` | Once, to import a legacy `POS.db` (`docs/rollback.md`) |
