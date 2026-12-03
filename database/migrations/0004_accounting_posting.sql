-- 0004: accounting, bank accounts, expense detail and posting controls.
-- No chart of accounts or active posting rule is seeded: the real coding is owner/accountant-controlled.

ALTER TABLE WeighbridgeOperations ADD COLUMN ProductId INTEGER NULL REFERENCES Products(Id);

CREATE TABLE IF NOT EXISTS PurchaseInvoiceSources (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PurchaseInvoiceId INTEGER NOT NULL,
    WeighbridgeOperationId INTEGER NOT NULL UNIQUE,
    SourceNetKg TEXT NOT NULL,
    AllocatedKg TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY(PurchaseInvoiceId) REFERENCES PurchaseInvoices(Id),
    FOREIGN KEY(WeighbridgeOperationId) REFERENCES WeighbridgeOperations(Id),
    UNIQUE(PurchaseInvoiceId, WeighbridgeOperationId)
);
CREATE INDEX IF NOT EXISTS IX_PurchaseInvoiceSources_Invoice
    ON PurchaseInvoiceSources(PurchaseInvoiceId);

CREATE TABLE IF NOT EXISTS BankAccounts (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    AccountCode TEXT NOT NULL UNIQUE,
    BankId INTEGER NOT NULL,
    AccountTitle TEXT NOT NULL,
    AccountNo TEXT,
    CardNo TEXT,
    Iban TEXT,
    IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1)),
    Notes TEXT,
    FOREIGN KEY(BankId) REFERENCES Banks(Id)
);

CREATE TABLE IF NOT EXISTS BankTransactions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId INTEGER NOT NULL UNIQUE,
    BankAccountId INTEGER NOT NULL,
    PartyId INTEGER,
    Direction TEXT NOT NULL CHECK(Direction IN ('IN','OUT')),
    AmountRial INTEGER NOT NULL CHECK(AmountRial > 0),
    TransactionAt TEXT NOT NULL,
    ReferenceNo TEXT,
    PaymentTransactionId INTEGER UNIQUE,
    JournalEntryId INTEGER,
    Description TEXT,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(BankAccountId) REFERENCES BankAccounts(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(PaymentTransactionId) REFERENCES PaymentTransactions(Id),
    FOREIGN KEY(JournalEntryId) REFERENCES JournalEntries(Id)
);

CREATE TABLE IF NOT EXISTS ExpenseDocuments (
    DocumentId INTEGER PRIMARY KEY,
    ExpenseCategoryId INTEGER NOT NULL,
    PayeePartyId INTEGER,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    PaymentMethod TEXT NOT NULL CHECK(PaymentMethod IN ('UNPAID','CASH','BANK_TRANSFER','CHEQUE','DEDUCT_FROM_PROCEEDS')),
    BankAccountId INTEGER,
    PaymentTransactionId INTEGER,
    CostCenterCode TEXT,
    SourceSaleInvoiceId INTEGER,
    Treatment TEXT NOT NULL DEFAULT 'COMPANY_EXPENSE'
        CHECK(Treatment IN ('COMPANY_EXPENSE','DEDUCT_FROM_PROCEEDS')),
    Description TEXT,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(ExpenseCategoryId) REFERENCES ExpenseCategories(Id),
    FOREIGN KEY(PayeePartyId) REFERENCES Parties(Id),
    FOREIGN KEY(BankAccountId) REFERENCES BankAccounts(Id),
    FOREIGN KEY(PaymentTransactionId) REFERENCES PaymentTransactions(Id),
    FOREIGN KEY(SourceSaleInvoiceId) REFERENCES SaleInvoices(Id)
);
CREATE TABLE IF NOT EXISTS ExpenseLines (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ExpenseDocumentId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    ExpenseCategoryId INTEGER NOT NULL,
    Description TEXT NOT NULL,
    AmountRial INTEGER NOT NULL CHECK(AmountRial >= 0),
    CostCenterCode TEXT,
    FOREIGN KEY(ExpenseDocumentId) REFERENCES ExpenseDocuments(DocumentId),
    FOREIGN KEY(ExpenseCategoryId) REFERENCES ExpenseCategories(Id),
    UNIQUE(ExpenseDocumentId, LineNo)
);

CREATE TABLE IF NOT EXISTS ChartOfAccounts (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    AccountCode TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    AccountType TEXT NOT NULL CHECK(AccountType IN ('ASSET','LIABILITY','EQUITY','REVENUE','EXPENSE','CONTRA_ASSET','CONTRA_REVENUE')),
    NormalSide TEXT NOT NULL CHECK(NormalSide IN ('DEBIT','CREDIT')),
    ParentId INTEGER,
    IsPostable INTEGER NOT NULL DEFAULT 1 CHECK(IsPostable IN (0,1)),
    IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1)),
    IsSystemDefault INTEGER NOT NULL DEFAULT 0 CHECK(IsSystemDefault IN (0,1)),
    Notes TEXT,
    FOREIGN KEY(ParentId) REFERENCES ChartOfAccounts(Id)
);
CREATE INDEX IF NOT EXISTS IX_ChartOfAccounts_Parent ON ChartOfAccounts(ParentId, AccountCode);

CREATE TABLE IF NOT EXISTS PostingRules (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RuleCode TEXT NOT NULL,
    Version INTEGER NOT NULL,
    SourceDocumentType TEXT NOT NULL,
    Title TEXT NOT NULL,
    IsActive INTEGER NOT NULL DEFAULT 0 CHECK(IsActive IN (0,1)),
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    ApprovedAt TEXT,
    ApprovedBy INTEGER,
    Notes TEXT,
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(ApprovedBy) REFERENCES AppUsers(Id),
    UNIQUE(RuleCode, Version)
);
CREATE UNIQUE INDEX IF NOT EXISTS UX_PostingRules_OneActive
    ON PostingRules(RuleCode) WHERE IsActive=1;

CREATE TABLE IF NOT EXISTS PostingRuleLines (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PostingRuleId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    AccountId INTEGER NOT NULL,
    Side TEXT NOT NULL CHECK(Side IN ('DEBIT','CREDIT')),
    AmountSource TEXT NOT NULL,
    Multiplier TEXT NOT NULL DEFAULT '1',
    RequiresParty INTEGER NOT NULL DEFAULT 0 CHECK(RequiresParty IN (0,1)),
    CostCenterCode TEXT,
    MemoTemplate TEXT,
    FOREIGN KEY(PostingRuleId) REFERENCES PostingRules(Id),
    FOREIGN KEY(AccountId) REFERENCES ChartOfAccounts(Id),
    UNIQUE(PostingRuleId, LineNo)
);

CREATE TABLE IF NOT EXISTS JournalEntries (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    EntryNo TEXT NOT NULL UNIQUE,
    EntryDate TEXT NOT NULL,
    DocumentId INTEGER NOT NULL UNIQUE,
    SourceDocumentType TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'DRAFT' CHECK(Status IN ('DRAFT','POSTED','REVERSED')),
    ReversalOfEntryId INTEGER,
    IdempotencyKey TEXT NOT NULL UNIQUE,
    Description TEXT,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    PostedAt TEXT,
    PostedBy INTEGER,
    FOREIGN KEY(DocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(ReversalOfEntryId) REFERENCES JournalEntries(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(PostedBy) REFERENCES AppUsers(Id)
);
CREATE INDEX IF NOT EXISTS IX_JournalEntries_Date ON JournalEntries(EntryDate, EntryNo);
CREATE INDEX IF NOT EXISTS IX_JournalEntries_SourceType ON JournalEntries(SourceDocumentType, EntryDate);

CREATE TABLE IF NOT EXISTS JournalLines (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    JournalEntryId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    AccountId INTEGER NOT NULL,
    PartyId INTEGER,
    DebitRial INTEGER NOT NULL DEFAULT 0 CHECK(DebitRial >= 0),
    CreditRial INTEGER NOT NULL DEFAULT 0 CHECK(CreditRial >= 0),
    CostCenterCode TEXT,
    Memo TEXT,
    FOREIGN KEY(JournalEntryId) REFERENCES JournalEntries(Id),
    FOREIGN KEY(AccountId) REFERENCES ChartOfAccounts(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    UNIQUE(JournalEntryId, LineNo),
    CHECK((DebitRial > 0 AND CreditRial = 0) OR (CreditRial > 0 AND DebitRial = 0))
);
CREATE INDEX IF NOT EXISTS IX_JournalLines_Account ON JournalLines(AccountId, JournalEntryId);
CREATE INDEX IF NOT EXISTS IX_JournalLines_Party ON JournalLines(PartyId, JournalEntryId);

ALTER TABLE ChequeRegister ADD COLUMN BankAccountId INTEGER NULL REFERENCES BankAccounts(Id);
ALTER TABLE ChequeEvents ADD COLUMN EventDocumentId INTEGER NULL REFERENCES Documents(Id);
ALTER TABLE ChequeEvents ADD COLUMN PostingStatus TEXT NOT NULL DEFAULT 'NOT_REQUIRED';

CREATE INDEX IF NOT EXISTS IX_ChequeRegister_DueDate_Status
    ON ChequeRegister(DueDate, InstrumentStatus);
CREATE INDEX IF NOT EXISTS IX_ExpenseDocuments_Category
    ON ExpenseDocuments(ExpenseCategoryId, DocumentId);

CREATE TRIGGER IF NOT EXISTS TR_JournalLines_NoUpdatePosted
BEFORE UPDATE ON JournalLines
WHEN (SELECT Status FROM JournalEntries WHERE Id=OLD.JournalEntryId)='POSTED'
BEGIN
    SELECT RAISE(ABORT, 'Posted journal lines are immutable');
END;
CREATE TRIGGER IF NOT EXISTS TR_JournalLines_NoDeletePosted
BEFORE DELETE ON JournalLines
WHEN (SELECT Status FROM JournalEntries WHERE Id=OLD.JournalEntryId)='POSTED'
BEGIN
    SELECT RAISE(ABORT, 'Posted journal lines are immutable');
END;
CREATE TRIGGER IF NOT EXISTS TR_JournalEntry_BalanceBeforePost
BEFORE UPDATE OF Status ON JournalEntries
WHEN NEW.Status='POSTED'
BEGIN
    SELECT CASE WHEN
        COALESCE((SELECT SUM(DebitRial) FROM JournalLines WHERE JournalEntryId=NEW.Id),0)
        <> COALESCE((SELECT SUM(CreditRial) FROM JournalLines WHERE JournalEntryId=NEW.Id),0)
        OR COALESCE((SELECT SUM(DebitRial) FROM JournalLines WHERE JournalEntryId=NEW.Id),0)=0
    THEN RAISE(ABORT, 'Journal entry is not balanced') END;
END;

CREATE VIEW IF NOT EXISTS vw_GeneralLedger AS
SELECT je.Id AS JournalEntryId, je.EntryNo, je.EntryDate, d.DocumentNo, d.DocumentType,
       a.AccountCode, a.Title AS AccountTitle, jl.PartyId, COALESCE(p.Name,'') AS PartyName,
       jl.DebitRial, jl.CreditRial, jl.CostCenterCode, jl.Memo, je.Description
FROM JournalLines jl
JOIN JournalEntries je ON je.Id=jl.JournalEntryId
JOIN ChartOfAccounts a ON a.Id=jl.AccountId
JOIN Documents d ON d.Id=je.DocumentId
LEFT JOIN Parties p ON p.Id=jl.PartyId
WHERE je.Status='POSTED';

CREATE VIEW IF NOT EXISTS vw_PartyLedger AS
SELECT je.Id AS JournalEntryId, je.EntryNo, je.EntryDate, d.DocumentNo, d.DocumentType,
       jl.PartyId, p.Name AS PartyName, a.AccountCode, a.Title AS AccountTitle,
       jl.DebitRial, jl.CreditRial, jl.Memo
FROM JournalLines jl
JOIN JournalEntries je ON je.Id=jl.JournalEntryId
JOIN Documents d ON d.Id=je.DocumentId
JOIN ChartOfAccounts a ON a.Id=jl.AccountId
JOIN Parties p ON p.Id=jl.PartyId
WHERE je.Status='POSTED';

-- Seed expense taxonomy only; it creates no accounting or operational transactions.
INSERT OR IGNORE INTO ExpenseCategories(Code,Title,ParentId,LedgerAccountCode,IsActive) VALUES
 ('EXP-HR','نیروی انسانی',NULL,NULL,1),
 ('EXP-TRANSPORT','حمل‌ونقل',NULL,NULL,1),
 ('EXP-UTILITIES','انرژی و تأسیسات',NULL,NULL,1),
 ('EXP-REPAIR','تعمیرات و نگهداری',NULL,NULL,1),
 ('EXP-PACK','بسته‌بندی و ملزومات',NULL,NULL,1),
 ('EXP-RENT','اجاره و خدمات',NULL,NULL,1),
 ('EXP-ADMIN','اداری و عمومی',NULL,NULL,1),
 ('EXP-SALES','فروش و کمیسیون',NULL,NULL,1),
 ('EXP-BANK','کارمزد بانکی',NULL,NULL,1),
 ('EXP-TAX','بیمه و مالیات',NULL,NULL,1),
 ('EXP-MISC','متفرقه',NULL,NULL,1);
