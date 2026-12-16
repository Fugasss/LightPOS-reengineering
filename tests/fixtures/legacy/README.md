# Legacy database fixture

`POS.db` is a synthetic database in the schema of the legacy application (NHibernate 4, SQLite).
It is the input of the legacy importer in phase 4. Do not edit it by hand.

Created by `scripts/create-legacy-fixture.ps1`, which compiled and ran `CreateLegacyFixture.cs`
against the legacy backend. `POS.log` is the output of the run that produced the committed file,
with its SHA-256. Salts and audit timestamps change on every run.

The generator was removed in phase 6 together with the legacy backend it needs; the file is now
frozen. The generator is in the history up to commit `faa8fab`.

## Content

| Table | Rows | Notes |
|---|---|---|
| `Users` | 3 | see below |
| `Categories` | 2 | Drinks (tax 0.23), Bakery (tax 0.06) |
| `Products` | 5 | one product, "Gift bag", has no category (finding F4) |
| `UserActions` | 13 | logins, log-outs, created users, categories and products, one sale |
| `Sales` | 1 | stored only with a workaround, see below |
| `Customers`, `SaleToCustomer` | 1 each | the customer of that sale |

## Users

All data is synthetic. These passwords exist only in this fixture.

| User | Password | Permissions |
|---|---|---|
| Administrator | `admin-fixture-1` | All |
| Cashier | `cashier-fixture-1` | DoSale, PrintReceipt |
| Stock clerk | `clerk-fixture-1` | CreateProducts, ModifyProducts, RemoveProducts |

## The sale

The generator tries to store a sale (2 x still water, 3 x bread roll) three times:

1. The application path (user from `GetUsers()` as after login, `GlobalStorage.DefaultCustomer`)
   fails with `HibernateException: collection is not associated with any session`.
2. With the user's sales loaded but the default customer it fails with `NullReferenceException`,
   because the default customer has `Sales == null` (finding F2).
3. With both worked around, the sale is stored. Its total is the unrounded `5.1210`.

So the stored sale shows the legacy schema with data, but no unmodified legacy application can
produce it.
