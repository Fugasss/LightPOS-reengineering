# Threat model

LightPOS is a local Windows desktop application for one shop terminal. It is a course project and is
not for real sales: card payments and receipts are mocks. This page lists what is protected, from
whom, and where the protection ends.

## System and trust boundaries

```mermaid
flowchart LR
    subgraph account["Windows account of the shop (trust boundary)"]
        ui["LightPOS.exe<br/>windows and presenters"]
        core["Core services<br/>permissions, audit, throttle"]
        db[("LightPOS.db<br/>%LOCALAPPDATA%\\LightPOS")]
        files["receipts\\, logs\\, backups\\"]
        ui --> core --> db
        core --> files
    end
    staff(["Cashier, manager, administrator"]) -- "user name and password" --> ui
    core -- "HTTP, localhost only (MOCK)" --> mock["LightPOS.PaymentMock<br/>optional container"]
    legacy[("legacy POS.db")] -- "read-only import" --> core
```

The Windows account is the outer boundary. Inside it, the application separates its own users by
user name, password and permissions. Everything the application stores is a file of that account.

## Assets

| Asset | Why it matters |
|---|---|
| Sales, products and prices | Wrong prices or lost sales cost money and break the books. |
| User accounts and permissions | Decide who may sell, change prices or manage users. |
| Audit log | Shows who did what; needed to settle disputes. |
| Password hashes | A leaked weak hash gives away the password, often reused elsewhere. |

## Threats and what answers them

| Threat | Answer | Where it is tested |
|---|---|---|
| A colleague guesses another user's password at the terminal | Stored doubling wait after three failures, up to 15 minutes, also for unknown names (S5) | `AuthenticationServiceTests`, `SignInThrottleTests` |
| A stolen database file gives away passwords | PBKDF2-HMAC-SHA256, 600,000 iterations, random salt, constant-time comparison; legacy hashes are replaced at the next sign-in (S4) | `Pbkdf2PasswordHasherTests`, `LegacyImporterTests` |
| Weak new passwords | 15 to 128 characters, checked in the service | `UserServiceTests` |
| A cashier does what only a manager may do, through any window or a direct call | Every operation checks its permission in the service; the windows only hide what would be refused (S3) | `PermissionTests` (13 operations) |
| A user with user rights makes themselves or an accomplice administrator | Only permissions the actor holds can be granted; nobody changes their own (S8) | `PermissionTests` |
| The last administrator is locked out of user management | The service refuses to deactivate or demote the last administrator | `UserServiceTests` |
| Actions cannot be traced | Sign-ins, failures, blocked attempts, user, catalogue and sale changes are audited with the UTC time (S6) | `AuthenticationServiceTests`, `UserServiceTests`, `CatalogServiceTests`, `SaleServiceTests` |
| A file planted in the working directory runs code | No `BinaryFormatter` cache and no plug-in loading any more; the legacy backend is removed (S1, S2) | `ArchitectureTests.Application_LoadsNoPluginsAndUsesNoBinaryFormatter` |
| A card is charged twice after a timeout | The payment id is the idempotency key; after a timeout the client asks for the status instead of charging again | `PaymentMockTests`, `PaymentSaleTests` |
| A vulnerable or replaced dependency | Lock files with locked restore in CI, vulnerable-package check, actions pinned by commit, Dependabot and CodeQL (S7); the pinned SDK and runtime image are checked against the .NET security releases (S9) | CI workflows, `scripts/check-dotnet-runtime.ps1` |

## Limits

- **Whoever controls the Windows account controls the data.** The database, receipts, logs and
  backups are plain files of the account. Anyone who can sign in to Windows as the shop, or an
  administrator of the computer, can copy or edit them, including the audit log and the stored
  wait. The application cannot prevent this; Windows sign-in, disk encryption (BitLocker) and
  separate Windows accounts are the controls for it.
- The database is not encrypted, and the audit log is not tamper-evident.
- The sign-in wait can be used to annoy: typing a colleague's name wrongly makes them wait up to
  15 minutes. This is accepted for a shop terminal; the wait never locks an account for good.
- Users imported from the legacy application keep their password, however short, until someone
  changes it. Sign-in does not enforce the length.
- There is one shared terminal and no second factor, so a password seen over the shoulder is
  enough to sign in as that user.
- The payment terminal and the receipt printer are mocks. The HTTP mock has no authentication and
  no TLS; it must listen on the local computer only, as the container set-up does.
- The legacy `POS.db` and its backup copies keep the old one-round SHA-256 hashes. After a
  migration they should be stored safely or deleted once the rollback period is over.
