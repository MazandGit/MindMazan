-- MindMazan migration proposal 0003: invoices, sorting, payments and cheques.
-- Depends on migration 0002. Not yet wired to runtime migration runner.
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS ProductGrades (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL,
    GradeCode TEXT NOT NULL,
    Title TEXT NOT NULL,
    SortOrder INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY(ProductId) REFERENCES Products(Id),
    UNIQUE(ProductId, GradeCode)
);

CREATE TABLE IF NOT EXISTS PurchaseInvoices (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId INTEGER NOT NULL UNIQUE,
    PartyId INTEGER NOT NULL,
    PhysicalInvoiceNo TEXT,
    ContractType TEXT,
    SubtotalRial INTEGER NOT NULL DEFAULT 0,
    DiscountRial INTEGER NOT NULL DEFAULT 0,
    VatRial INTEGER NOT NULL DEFAULT 0,
    OtherAdjustmentsRial INTEGER NOT NULL DEFAULT 0,
    FinalAmountRial INTEGER NOT NULL DEFAULT 0,
    BasketDeductionDefault INTEGER NOT NULL DEFAULT 1 CHECK(BasketDeductionDefault IN (0,1)),
    CalculationSnapshotJson TEXT NOT NULL,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id)
);

CREATE TABLE IF NOT EXISTS PurchaseInvoiceLines (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PurchaseInvoiceId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    WeighbridgeOperationId INTEGER NOT NULL,
    ProductId INTEGER NOT NULL,
    ProductGradeId INTEGER,
    AllocatedSourceKg TEXT NOT NULL,
    BasketCount INTEGER NOT NULL DEFAULT 0,
    BasketUnitKg TEXT NOT NULL DEFAULT '0',
    DeductBasketWeight INTEGER NOT NULL DEFAULT 1 CHECK(DeductBasketWeight IN (0,1)),
    LossPercent TEXT NOT NULL DEFAULT '0',
    WastePercent TEXT NOT NULL DEFAULT '0',
    PayableKg TEXT NOT NULL,
    UnitPriceRial TEXT NOT NULL,
    LineAmountRial INTEGER NOT NULL,
    Notes TEXT,
    FOREIGN KEY(PurchaseInvoiceId) REFERENCES PurchaseInvoices(Id),
    FOREIGN KEY(WeighbridgeOperationId) REFERENCES WeighbridgeOperations(Id),
    FOREIGN KEY(ProductId) REFERENCES Products(Id),
    FOREIGN KEY(ProductGradeId) REFERENCES ProductGrades(Id),
    UNIQUE(PurchaseInvoiceId, LineNo)
);
CREATE INDEX IF NOT EXISTS IX_PurchaseInvoiceLines_Weighbridge
    ON PurchaseInvoiceLines(WeighbridgeOperationId);

CREATE TABLE IF NOT EXISTS SaleInvoices (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId INTEGER NOT NULL UNIQUE,
    WeighbridgeExitOperationId INTEGER NOT NULL UNIQUE,
    PartyId INTEGER NOT NULL,
    SaleMode TEXT NOT NULL CHECK(SaleMode IN ('CONSIGNMENT','OUTRIGHT')),
    PhysicalInvoiceNo TEXT,
    DeclaredAmountRial INTEGER NOT NULL DEFAULT 0,
    SystemCalculatedGrossRial INTEGER NOT NULL DEFAULT 0,
    CommissionPercent TEXT NOT NULL DEFAULT '0',
    CommissionRial INTEGER NOT NULL DEFAULT 0,
    DeclaredNetRial INTEGER NOT NULL DEFAULT 0,
    SystemCalculatedNetRial INTEGER NOT NULL DEFAULT 0,
    NetVarianceRial INTEGER NOT NULL DEFAULT 0,
    CalculationSnapshotJson TEXT NOT NULL,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(WeighbridgeExitOperationId) REFERENCES WeighbridgeOperations(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id)
);

CREATE TABLE IF NOT EXISTS SaleInvoiceLines (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SaleInvoiceId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    ProductId INTEGER NOT NULL,
    ProductGradeId INTEGER,
    BasketTypeCode TEXT,
    BasketCount INTEGER NOT NULL DEFAULT 0,
    GrossKg TEXT NOT NULL,
    LossPercent TEXT NOT NULL DEFAULT '0',
    SaleableKg TEXT NOT NULL,
    UnitPriceRial TEXT NOT NULL,
    SystemCalculatedAmountRial INTEGER NOT NULL,
    Notes TEXT,
    FOREIGN KEY(SaleInvoiceId) REFERENCES SaleInvoices(Id),
    FOREIGN KEY(ProductId) REFERENCES Products(Id),
    FOREIGN KEY(ProductGradeId) REFERENCES ProductGrades(Id),
    UNIQUE(SaleInvoiceId, LineNo)
);

CREATE TABLE IF NOT EXISTS ExpenseCategories (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    ParentId INTEGER,
    LedgerAccountCode TEXT,
    IsActive INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY(ParentId) REFERENCES ExpenseCategories(Id)
);

CREATE TABLE IF NOT EXISTS PaymentTransactions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId INTEGER NOT NULL UNIQUE,
    PartyId INTEGER NOT NULL,
    PaymentDirection TEXT NOT NULL CHECK(PaymentDirection IN ('PAYMENT','RECEIPT')),
    Method TEXT NOT NULL CHECK(Method IN ('CASH','BANK_TRANSFER','CHEQUE','OTHER')),
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    BankCode TEXT,
    ChequeNo TEXT,
    DueDate TEXT,
    InstrumentStatus TEXT,
    ReferenceNo TEXT,
    Description TEXT,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id)
);

CREATE TABLE IF NOT EXISTS InvoicePaymentAllocations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PaymentTransactionId INTEGER NOT NULL,
    TargetDocumentId INTEGER NOT NULL,
    AllocatedAmountRial INTEGER NOT NULL CHECK(AllocatedAmountRial >= 0),
    FOREIGN KEY(PaymentTransactionId) REFERENCES PaymentTransactions(Id),
    FOREIGN KEY(TargetDocumentId) REFERENCES Documents(Id),
    UNIQUE(PaymentTransactionId, TargetDocumentId)
);

CREATE TABLE IF NOT EXISTS SaleInvoiceCharges (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SaleInvoiceId INTEGER NOT NULL,
    ChargeType TEXT NOT NULL CHECK(ChargeType IN ('COMMISSION','TRANSPORT','MISC')),
    Treatment TEXT NOT NULL CHECK(Treatment IN ('COMPANY_PAID','DEDUCT_FROM_PROCEEDS')),
    ExpenseCategoryId INTEGER,
    PayeePartyId INTEGER,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    PaymentTransactionId INTEGER,
    Description TEXT,
    FOREIGN KEY(SaleInvoiceId) REFERENCES SaleInvoices(Id),
    FOREIGN KEY(ExpenseCategoryId) REFERENCES ExpenseCategories(Id),
    FOREIGN KEY(PayeePartyId) REFERENCES Parties(Id),
    FOREIGN KEY(PaymentTransactionId) REFERENCES PaymentTransactions(Id)
);
CREATE INDEX IF NOT EXISTS IX_SaleInvoiceCharges_Invoice
    ON SaleInvoiceCharges(SaleInvoiceId, ChargeType);

CREATE TABLE IF NOT EXISTS ChequeRegister (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ChequeNo TEXT NOT NULL,
    BankCode TEXT NOT NULL,
    Direction TEXT NOT NULL CHECK(Direction IN ('PAYABLE','RECEIVABLE')),
    PartyId INTEGER,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    IssueDate TEXT,
    DueDate TEXT NOT NULL,
    InstrumentStatus TEXT NOT NULL DEFAULT 'ISSUED',
    SourcePaymentId INTEGER,
    Notes TEXT,
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(SourcePaymentId) REFERENCES PaymentTransactions(Id),
    UNIQUE(BankCode, ChequeNo, Direction)
);
CREATE TABLE IF NOT EXISTS ChequeEvents (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ChequeId INTEGER NOT NULL,
    EventType TEXT NOT NULL CHECK(EventType IN ('ISSUED','DELIVERED','DEPOSITED','CLEARED','BOUNCED','CANCELLED','CORRECTED')),
    EventAt TEXT NOT NULL,
    ReferenceNo TEXT,
    Notes TEXT,
    CreatedBy INTEGER NOT NULL,
    FOREIGN KEY(ChequeId) REFERENCES ChequeRegister(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id)
);

CREATE TABLE IF NOT EXISTS SortingBatches (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    BatchCode TEXT NOT NULL UNIQUE,
    BatchDate TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'REVIEW',
    TotalInputKg TEXT NOT NULL DEFAULT '0',
    TotalOutputKg TEXT NOT NULL DEFAULT '0',
    WasteKg TEXT NOT NULL DEFAULT '0',
    VarianceKg TEXT NOT NULL DEFAULT '0',
    Notes TEXT,
    CreatedBy INTEGER NOT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id)
);

CREATE TABLE IF NOT EXISTS SortingBatchInputs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SortingBatchId INTEGER NOT NULL,
    WeighbridgeOperationId INTEGER NOT NULL,
    AllocatedKg TEXT NOT NULL,
    FOREIGN KEY(SortingBatchId) REFERENCES SortingBatches(Id),
    FOREIGN KEY(WeighbridgeOperationId) REFERENCES WeighbridgeOperations(Id),
    UNIQUE(SortingBatchId, WeighbridgeOperationId)
);

CREATE TABLE IF NOT EXISTS SortingOutputs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SortingBatchId INTEGER NOT NULL,
    ProductId INTEGER NOT NULL,
    ProductGradeId INTEGER,
    OutputKg TEXT NOT NULL,
    PackageCount INTEGER NOT NULL DEFAULT 0,
    BasketCount INTEGER NOT NULL DEFAULT 0,
    SaleInvoiceLineId INTEGER,
    Notes TEXT,
    FOREIGN KEY(SortingBatchId) REFERENCES SortingBatches(Id),
    FOREIGN KEY(ProductId) REFERENCES Products(Id),
    FOREIGN KEY(ProductGradeId) REFERENCES ProductGrades(Id),
    FOREIGN KEY(SaleInvoiceLineId) REFERENCES SaleInvoiceLines(Id)
);

CREATE TABLE IF NOT EXISTS RiceBatches (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    BatchCode TEXT NOT NULL UNIQUE,
    BatchDate TEXT NOT NULL,
    PaddyInputKg TEXT NOT NULL,
    Notes TEXT,
    Status TEXT NOT NULL DEFAULT 'REVIEW'
);
CREATE TABLE IF NOT EXISTS RiceOutputs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RiceBatchId INTEGER NOT NULL,
    OutputType TEXT NOT NULL CHECK(OutputType IN ('RICE','BROKEN','BRAN','WASTE','OTHER')),
    OutputKg TEXT NOT NULL,
    ProductId INTEGER,
    Notes TEXT,
    FOREIGN KEY(RiceBatchId) REFERENCES RiceBatches(Id),
    FOREIGN KEY(ProductId) REFERENCES Products(Id)
);

-- Seed the approved initial TV Wall pages. This is configuration, not business data.
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'ops', 1, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'sorting', 2, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'partner', 3, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'finance', 4, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'inventory', 5, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'cheques', 6, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'workforce', 7, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'rice', 8, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';
INSERT OR IGNORE INTO TvWallPages(ProfileId, PageKey, SortOrder, DurationSeconds, IsEnabled)
SELECT Id, 'market', 9, 10, 1 FROM TvWallProfiles WHERE ProfileCode='EXECUTIVE_DEFAULT';

INSERT OR IGNORE INTO ExternalProviders(ProviderKey, Title, BaseUrl, CacheSeconds, MinimumIntervalSeconds, Attribution, IsEnabled)
VALUES
 ('nerkhara','نرخ‌آرا','https://nerkhara.com/api/v1/',600,60,'NerkhAra — nerkhara.com',0),
 ('frankfurter','Frankfurter','https://api.frankfurter.dev/v2/',86400,60,'Frankfurter',0),
 ('tabloo','Tabloo / TGJU mirror',NULL,1800,300,'Tabloo source attribution required',0),
 ('custom','Custom JSON provider',NULL,300,30,NULL,0),
 ('gdelt','GDELT DOC','https://api.gdeltproject.org/api/v2/doc/doc',900,5,'The GDELT Project — gdeltproject.org',0),
 ('rss','RSS / Atom',NULL,900,60,'Original publisher attribution',0),
 ('weather','Weather provider',NULL,1800,300,'Provider-specific attribution/license required',0);
