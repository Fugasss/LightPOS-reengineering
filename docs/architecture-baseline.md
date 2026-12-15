# Architecture at the baseline

State of `v0-legacy-baseline` (upstream commit `8ed918f`, 2018-09-18), as built in phase 0.
Sources: the project files, the code, and the schema of `tests/fixtures/legacy/POS.db`, which the
legacy backend created. Size and complexity figures are in `docs/evidence/baseline/summary.md`.

## 1. Projects and dependencies

```mermaid
flowchart TB
    subgraph solution [LightPOS.sln]
        App["LightPOS<br/>WinForms executable<br/>forms, controls, cash payment"]
        Backend["Backend<br/>class library<br/>domain, NHibernate, settings, payments"]
        Shared["SharedResources<br/>shared project<br/>images"]
        Bank["LightBankBackend<br/>class library<br/>not referenced, does not compile"]
    end
    UI["ModernUIDoneRight<br/>UI library<br/>(was a DLL outside the repository,<br/>vendored in external/ in phase 0)"]
    NH["NHibernate 4.1, FluentNHibernate 2,<br/>System.Data.SQLite 1.0.108"]
    WF["System.Windows.Forms,<br/>System.Drawing, Transitions"]
    MEF["System.ComponentModel.Composition<br/>(MEF)"]

    App --> Backend
    App --> UI
    App -. imports .-> Shared
    Backend --> UI
    Backend --> WF
    Backend --> NH
    Backend --> MEF
    Bank --> Backend
    Bank --> NH
```

The backend references WinForms, `System.Drawing` and the UI library (finding A4), so there is no
layer without UI. `LightBankBackend` references NHibernate 4.0 while `Backend` uses 4.1, which is why
it does not compile (phase 0, step 8).

## 2. Main classes

```mermaid
classDiagram
    class User {
        +int UserId
        +string UserName
        +string HashedPassword
        +string Salt
        +UserPermission Permissions
        +IList~UserAction~ Actions
        +IList~Sale~ Sales
        +CreateUser(name, password, permissions)$ User
        +CheckPassword(password) bool
        +HasPermission(permission) bool
    }
    class UserPermission {
        <<flags enum>>
        DoSale
        PrintReceipt
        CreateUser
        RemoveUser
        ModifyUser
        ApplyDiscount
        CreateProducts
        ModifyProducts
        RemoveProducts
    }
    class UserAction {
        +int Id
        +Action Event
        +string Description
        +DateTime Time
    }
    class Product {
        +int Id
        +string Barcode
        +string Name
        +Category Category
        +int Quantity
        +decimal UnitPrice
        +decimal Price
        +CalculatePrice() decimal
        +CalculateUnitPrice() decimal
    }
    class Category {
        +int Id
        +string Name
        +decimal Tax
    }
    class Sale {
        +int Id
        +IList~Product~ Products
        +decimal TotalPrice
        +decimal PaidPrice
        +decimal ChangePrice
        +Customer Customer
        +User User
    }
    class Customer {
        +int Id
        +string Name
        +string Street
        +string PhoneNumber
        +IList~Sale~ Sales
    }
    class DataManager {
        <<static>>
        +ISessionFactory SessionFactory
        +Initialize(file)
        +AddUser() AddProduct() AddCategory() AddSale()
        +CreateSale(customer, user, paid, products) Sale
        +LogAction(user, action, info)
        +GetUsers() GetProducts() GetCategories()
    }
    class GlobalStorage {
        <<static>>
        +User CurrentUser
        +CurrencyManager CurrencyManager
        +Customer DefaultCustomer
    }
    class CurrencyManager {
        +LoadCurrencies()
        +List~AbstractCurrency~ Currencies
    }
    class AbstractCurrency {
        <<abstract>>
        +RequestTransaction(ref state) TransactionResult
    }
    class MoneyCurrencyImpl
    class DataFactory {
        +CreateSessionFactory() ISessionFactory
    }
    class SessionTransactionWrapper {
        +Dispose()
    }

    User "1" *-- "many" UserAction : cascade delete
    User "1" *-- "many" Sale : cascade delete
    User --> UserPermission
    Product "many" --> "0..1" Category
    Sale "1" --> "many" Product : one-to-many
    Sale "many" --> "1" Customer
    Sale "many" --> "1" User
    Customer "many" -- "many" Sale
    AbstractCurrency <|-- MoneyCurrencyImpl
    CurrencyManager o-- AbstractCurrency : MEF discovery
    GlobalStorage --> CurrencyManager
    GlobalStorage --> User
    DataManager --> DataFactory
    DataManager ..> SessionTransactionWrapper
```

Notes linked to the findings of the plan:

- `Sale` to `Product` is one-to-many, so a product row belongs to at most one sale (D2), and
  `Quantity` lives on the product (D3). There is no date on `Sale` (D1).
- `User` cascades deletes to its sales and audit records (D4).
- `DataManager`, `GlobalStorage` and the settings manager are static and called from forms (A2).
- `CurrencyManager` finds payment methods with MEF in every assembly of the working directory (S2);
  `MoneyCurrencyImpl` is the only one (F1).
- `DataFactory` caches the NHibernate configuration in `nh.config` with `BinaryFormatter` (S1).
- `SessionTransactionWrapper.Dispose` commits and also disposes the shared session factory (A3).

## 3. Windows and navigation

```mermaid
flowchart LR
    Program --> Login[UserLoginForm]
    Login -- first start --> NewUser[ModifyUserForm<br/>create administrator]
    Login -- password --> Secure[SecureUserLoginForm]
    Login --> Menu[MainMenuForm]
    Menu --> POS[PointOfSaleForm]
    Menu --> Mgmt[ManagementForm]
    POS --> Picker[CurrencyPickerForm]
    Picker --> Cash[MoneyCurrencyForm<br/>cash payment]
    Mgmt --> Users[ModifyUserForm]
    Mgmt --> Prod[ModifyProductForm]
    Mgmt --> Cat[ModifyCategoryForm]
    Users --> Select[SelectUserForm]
    Users --> Secure
```

Every form derives from `TemplateForm` (a `ModernForm` of the UI library), except
`SecureUserLoginForm`, which derives from `ModernForm` directly. Several windows are started on new
threads with their own message loop (`HideAndRunInAnotherApplication`, finding A5).

## 4. Database

Schema generated by NHibernate's `SchemaExport` on the first start, read from the fixture:

```mermaid
erDiagram
    Users {
        integer UserId PK
        text UserName
        text HashedPassword
        text Salt
        int Permissions
    }
    UserActions {
        integer Id PK
        text Event
        text Description
        datetime Time
        int User_id FK
    }
    Categories {
        integer Id PK
        text Name
        numeric Tax
    }
    Products {
        integer Id PK
        text Name
        text Barcode UK
        numeric Price
        numeric UnitPrice
        int Quantity
        int Category_id FK
        int Sale_id FK
    }
    Sales {
        integer Id PK
        numeric TotalPrice
        numeric PaidPrice
        numeric ChangePrice
        int Customer_id FK
        int User_id FK
    }
    Customers {
        integer Id PK
        text Name
        text PhoneNumber
        text Street
    }
    SaleToCustomer {
        int Customer_id FK
        int Sale_id FK
    }
    StoredSetting {
        text Id PK
        text Data
    }

    Users ||--o{ UserActions : logs
    Users ||--o{ Sales : sells
    Categories |o--o{ Products : groups
    Sales |o--o{ Products : "contains (Sale_id on Products)"
    Customers |o--o{ Sales : "Customer_id"
    Customers ||--o{ SaleToCustomer : ""
    Sales ||--o{ SaleToCustomer : ""
```

Observations:

- `Products.Sale_id` makes D2 visible in the schema: a product row can be in one sale only.
- The sale-to-customer relation is stored twice: `Sales.Customer_id` and the many-to-many
  `SaleToCustomer` table.
- Money columns are `NUMERIC`; the stored total of the fixture sale is unrounded (`5.1210`).
- No column records the time of a sale; only `UserActions.Time` has a time, in local time.
- The database file `POS.db` and the cached configuration `nh.config` are created in the current
  working directory.

## 5. The sale path

From the code of `CurrencyPickerForm` and `MoneyCurrencyImpl`, and the run log of the fixture
generator (`tests/fixtures/legacy/POS.log`). Phase 1 confirms each step with a test.

```mermaid
sequenceDiagram
    actor Cashier
    participant POS as PointOfSaleForm
    participant Picker as CurrencyPickerForm
    participant Cash as MoneyCurrencyImpl
    participant DM as DataManager
    participant DB as SQLite

    Cashier->>POS: add products, pay
    POS->>Picker: open
    Cashier->>Picker: choose cash
    Picker->>Cash: RequestTransaction(ref state)
    Cash-->>Picker: Canceled (hard-coded return value, F1)
    Note over Picker,DM: Reached only if the result is Completed:
    Picker->>DM: CreateSale(DefaultCustomer, CurrentUser, paid, products)
    DM--xPicker: HibernateException, lazy Sales of CurrentUser (fixture log)
    Picker->>DM: AddSale(sale)
    DM--xPicker: NullReferenceException, DefaultCustomer.Sales is null (F2)
    DM->>DB: never reached
```
