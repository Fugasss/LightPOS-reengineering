CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);

BEGIN TRANSACTION;
CREATE TABLE "Categories" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Categories" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "TaxRateBasisPoints" INTEGER NOT NULL,
    CONSTRAINT "CK_Categories_TaxRate" CHECK (TaxRateBasisPoints >= 0 AND TaxRateBasisPoints < 10000)
);

CREATE TABLE "Users" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY AUTOINCREMENT,
    "UserName" TEXT COLLATE NOCASE NOT NULL,
    "PasswordHash" TEXT NOT NULL,
    "Permissions" INTEGER NOT NULL,
    "IsActive" INTEGER NOT NULL,
    CONSTRAINT "CK_Users_UserName" CHECK (length(trim(UserName)) > 0)
);

CREATE TABLE "Products" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
    "Barcode" TEXT NOT NULL,
    "Name" TEXT NOT NULL,
    "UnitPriceCents" INTEGER NOT NULL,
    "CategoryId" INTEGER NULL,
    CONSTRAINT "CK_Products_UnitPrice" CHECK (UnitPriceCents > 0),
    CONSTRAINT "FK_Products_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "AuditEntries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_AuditEntries" PRIMARY KEY AUTOINCREMENT,
    "TimestampUtcMs" INTEGER NOT NULL,
    "UserId" INTEGER NULL,
    "Action" TEXT NOT NULL,
    "Description" TEXT NOT NULL,
    CONSTRAINT "FK_AuditEntries_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "Sales" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Sales" PRIMARY KEY AUTOINCREMENT,
    "CreatedAtUtcMs" INTEGER NOT NULL,
    "CashierId" INTEGER NOT NULL,
    "CashierName" TEXT NOT NULL,
    "PaymentMethod" INTEGER NOT NULL,
    "AmountCents" INTEGER NOT NULL,
    "ReceivedCents" INTEGER NOT NULL,
    "ChangeCents" INTEGER NOT NULL,
    "PaymentReference" TEXT NULL,
    "Status" INTEGER NOT NULL,
    "TotalCents" INTEGER NOT NULL,
    CONSTRAINT "CK_Sales_Amount" CHECK (AmountCents > 0 AND AmountCents = TotalCents),
    CONSTRAINT "CK_Sales_Change" CHECK (ReceivedCents >= AmountCents AND ChangeCents = ReceivedCents - AmountCents),
    CONSTRAINT "FK_Sales_Users_CashierId" FOREIGN KEY ("CashierId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "SaleLines" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_SaleLines" PRIMARY KEY AUTOINCREMENT,
    "SaleId" INTEGER NOT NULL,
    "Position" INTEGER NOT NULL,
    "ProductId" INTEGER NOT NULL,
    "ProductName" TEXT NOT NULL,
    "Barcode" TEXT NOT NULL,
    "UnitPriceCents" INTEGER NOT NULL,
    "TaxRateBasisPoints" INTEGER NOT NULL,
    "Quantity" INTEGER NOT NULL,
    "LineTotalCents" INTEGER NOT NULL,
    CONSTRAINT "CK_SaleLines_Quantity" CHECK (Quantity >= 1),
    CONSTRAINT "CK_SaleLines_UnitPrice" CHECK (UnitPriceCents > 0),
    CONSTRAINT "FK_SaleLines_Sales_SaleId" FOREIGN KEY ("SaleId") REFERENCES "Sales" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_AuditEntries_TimestampUtcMs" ON "AuditEntries" ("TimestampUtcMs");

CREATE INDEX "IX_AuditEntries_UserId" ON "AuditEntries" ("UserId");

CREATE UNIQUE INDEX "IX_Products_Barcode" ON "Products" ("Barcode");

CREATE INDEX "IX_Products_CategoryId" ON "Products" ("CategoryId");

CREATE UNIQUE INDEX "IX_SaleLines_SaleId_Position" ON "SaleLines" ("SaleId", "Position");

CREATE INDEX "IX_Sales_CashierId" ON "Sales" ("CashierId");

CREATE INDEX "IX_Sales_CreatedAtUtcMs" ON "Sales" ("CreatedAtUtcMs");

CREATE UNIQUE INDEX "IX_Users_UserName" ON "Users" ("UserName");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215212257_InitialSchema', '10.0.16');

COMMIT;


