-- Migration 0005: payment allocations, immutable receipts, cost centers and flexible posting lines.
-- Existing migration files remain immutable. No operational master data is seeded.

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS CostCenters (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    CostCenterType TEXT NOT NULL DEFAULT 'OPERATIONS',
    IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1)),
    Notes TEXT,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id)
);

ALTER TABLE WorkGroups ADD COLUMN CostCenterCode TEXT;
ALTER TABLE DailyOverheadDistributions ADD COLUMN CostCenterCode TEXT;
ALTER TABLE DailyOverheadPools ADD COLUMN ExpenseDocumentId INTEGER NULL REFERENCES Documents(Id);
ALTER TABLE SaleInvoices ADD COLUMN VatRial INTEGER NOT NULL DEFAULT 0 CHECK(VatRial >= 0);
ALTER TABLE SaleInvoices ADD COLUMN VatTreatment TEXT NOT NULL DEFAULT 'NOT_APPLICABLE'
    CHECK(VatTreatment IN ('NOT_APPLICABLE','ADDED','INCLUDED'));

CREATE UNIQUE INDEX IF NOT EXISTS UX_DailyOverheadPools_ExpenseDocument
    ON DailyOverheadPools(ExpenseDocumentId) WHERE ExpenseDocumentId IS NOT NULL;

-- PostingRuleLines gains a nullable account for category-driven expense lines.
CREATE TABLE PostingRuleLines_v5 (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PostingRuleId INTEGER NOT NULL,
    LineNo INTEGER NOT NULL,
    AccountId INTEGER NULL,
    AccountSource TEXT NOT NULL DEFAULT 'FIXED' CHECK(AccountSource IN ('FIXED','EXPENSE_CATEGORY')),
    Side TEXT NOT NULL CHECK(Side IN ('DEBIT','CREDIT')),
    AmountSource TEXT NOT NULL,
    Multiplier TEXT NOT NULL DEFAULT '1',
    RequiresParty INTEGER NOT NULL DEFAULT 0 CHECK(RequiresParty IN (0,1)),
    CostCenterCode TEXT,
    MemoTemplate TEXT,
    FOREIGN KEY(PostingRuleId) REFERENCES PostingRules(Id),
    FOREIGN KEY(AccountId) REFERENCES ChartOfAccounts(Id),
    UNIQUE(PostingRuleId, LineNo),
    CHECK((AccountSource='FIXED' AND AccountId IS NOT NULL) OR
          (AccountSource='EXPENSE_CATEGORY' AND AccountId IS NULL))
);
INSERT INTO PostingRuleLines_v5
(Id,PostingRuleId,LineNo,AccountId,AccountSource,Side,AmountSource,Multiplier,RequiresParty,CostCenterCode,MemoTemplate)
SELECT Id,PostingRuleId,LineNo,AccountId,'FIXED',Side,AmountSource,Multiplier,RequiresParty,CostCenterCode,MemoTemplate
FROM PostingRuleLines;
DROP TABLE PostingRuleLines;
ALTER TABLE PostingRuleLines_v5 RENAME TO PostingRuleLines;

CREATE TABLE IF NOT EXISTS PaymentAllocationReversals (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    AllocationId INTEGER NOT NULL,
    ReversedAmountRial INTEGER NOT NULL CHECK(ReversedAmountRial > 0),
    Reason TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    ApprovedAt TEXT NOT NULL,
    ApprovedBy INTEGER NOT NULL,
    FOREIGN KEY(AllocationId) REFERENCES InvoicePaymentAllocations(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(ApprovedBy) REFERENCES AppUsers(Id)
);
CREATE INDEX IF NOT EXISTS IX_PaymentAllocationReversals_Allocation
    ON PaymentAllocationReversals(AllocationId);

CREATE TABLE IF NOT EXISTS SettlementReceiptSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ReceiptNo TEXT NOT NULL UNIQUE,
    ReceiptType TEXT NOT NULL CHECK(ReceiptType IN ('PAYMENT_RECEIPT','INVOICE_SETTLEMENT','CHEQUE_HANDOVER')),
    SourceDocumentId INTEGER NOT NULL,
    TargetDocumentId INTEGER,
    PartyId INTEGER NOT NULL,
    SnapshotJson TEXT NOT NULL,
    SnapshotSha256 TEXT NOT NULL,
    LegalTextVersion TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'ISSUED' CHECK(Status IN ('ISSUED','VOIDED','REPLACED')),
    SupersedesReceiptId INTEGER,
    CreatedAt TEXT NOT NULL,
    CreatedBy INTEGER NOT NULL,
    PrintCount INTEGER NOT NULL DEFAULT 0 CHECK(PrintCount >= 0),
    LastPrintedAt TEXT,
    VoidedAt TEXT,
    VoidedBy INTEGER,
    VoidReason TEXT,
    FOREIGN KEY(SourceDocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(TargetDocumentId) REFERENCES Documents(Id),
    FOREIGN KEY(PartyId) REFERENCES Parties(Id),
    FOREIGN KEY(SupersedesReceiptId) REFERENCES SettlementReceiptSnapshots(Id),
    FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
    FOREIGN KEY(VoidedBy) REFERENCES AppUsers(Id)
);
CREATE INDEX IF NOT EXISTS IX_SettlementReceiptSnapshots_Source
    ON SettlementReceiptSnapshots(SourceDocumentId, CreatedAt);
CREATE INDEX IF NOT EXISTS IX_SettlementReceiptSnapshots_Party
    ON SettlementReceiptSnapshots(PartyId, CreatedAt);

CREATE TRIGGER IF NOT EXISTS TRG_InvoicePaymentAllocations_InsertGuard
BEFORE INSERT ON InvoicePaymentAllocations
BEGIN
    SELECT CASE WHEN NEW.AllocatedAmountRial <= 0
        THEN RAISE(ABORT, 'Allocation amount must be greater than zero') END;
    SELECT CASE WHEN NOT EXISTS(SELECT 1 FROM PaymentTransactions WHERE Id=NEW.PaymentTransactionId)
        THEN RAISE(ABORT, 'Payment transaction not found') END;
    SELECT CASE WHEN NOT EXISTS(SELECT 1 FROM Documents WHERE Id=NEW.TargetDocumentId)
        THEN RAISE(ABORT, 'Target invoice not found') END;
    SELECT CASE WHEN (SELECT PartyId FROM PaymentTransactions WHERE Id=NEW.PaymentTransactionId)
                      <> (SELECT PartyId FROM Documents WHERE Id=NEW.TargetDocumentId)
        THEN RAISE(ABORT, 'Payment party does not match invoice party') END;
    SELECT CASE WHEN (SELECT PaymentDirection FROM PaymentTransactions WHERE Id=NEW.PaymentTransactionId)='PAYMENT'
                      AND (SELECT DocumentType FROM Documents WHERE Id=NEW.TargetDocumentId)<>'PURCHASE_INVOICE'
        THEN RAISE(ABORT, 'PAYMENT can only be allocated to purchase invoices') END;
    SELECT CASE WHEN (SELECT PaymentDirection FROM PaymentTransactions WHERE Id=NEW.PaymentTransactionId)='RECEIPT'
                      AND (SELECT DocumentType FROM Documents WHERE Id=NEW.TargetDocumentId)
                          NOT IN ('SALE_INVOICE_CONSIGNMENT','SALE_INVOICE_OUTRIGHT')
        THEN RAISE(ABORT, 'RECEIPT can only be allocated to sale invoices') END;
    SELECT CASE WHEN
        COALESCE((
            SELECT SUM(a.AllocatedAmountRial - COALESCE((
                SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id
            ),0))
            FROM InvoicePaymentAllocations a
            WHERE a.PaymentTransactionId=NEW.PaymentTransactionId
        ),0) + NEW.AllocatedAmountRial
        > (SELECT AmountRial FROM PaymentTransactions WHERE Id=NEW.PaymentTransactionId)
        THEN RAISE(ABORT, 'Payment allocation exceeds payment amount') END;
    SELECT CASE WHEN
        COALESCE((
            SELECT SUM(a.AllocatedAmountRial - COALESCE((
                SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id
            ),0))
            FROM InvoicePaymentAllocations a
            WHERE a.TargetDocumentId=NEW.TargetDocumentId
        ),0) + NEW.AllocatedAmountRial
        > (SELECT AmountRial FROM Documents WHERE Id=NEW.TargetDocumentId)
        THEN RAISE(ABORT, 'Invoice allocation exceeds invoice amount') END;
END;

CREATE TRIGGER IF NOT EXISTS TRG_InvoicePaymentAllocations_NoUpdate
BEFORE UPDATE ON InvoicePaymentAllocations
BEGIN
    SELECT RAISE(ABORT, 'Payment allocations are immutable; use an approved reversal');
END;
CREATE TRIGGER IF NOT EXISTS TRG_InvoicePaymentAllocations_NoDelete
BEFORE DELETE ON InvoicePaymentAllocations
BEGIN
    SELECT RAISE(ABORT, 'Payment allocations are immutable; use an approved reversal');
END;

CREATE TRIGGER IF NOT EXISTS TRG_PaymentAllocationReversals_InsertGuard
BEFORE INSERT ON PaymentAllocationReversals
BEGIN
    SELECT CASE WHEN NEW.ReversedAmountRial <= 0
        THEN RAISE(ABORT, 'Reversal amount must be greater than zero') END;
    SELECT CASE WHEN COALESCE((
        SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=NEW.AllocationId
    ),0) + NEW.ReversedAmountRial
       > (SELECT AllocatedAmountRial FROM InvoicePaymentAllocations WHERE Id=NEW.AllocationId)
        THEN RAISE(ABORT, 'Reversal exceeds original allocation') END;
END;
CREATE TRIGGER IF NOT EXISTS TRG_PaymentAllocationReversals_NoUpdate
BEFORE UPDATE ON PaymentAllocationReversals
BEGIN
    SELECT RAISE(ABORT, 'Allocation reversals are immutable');
END;
CREATE TRIGGER IF NOT EXISTS TRG_PaymentAllocationReversals_NoDelete
BEFORE DELETE ON PaymentAllocationReversals
BEGIN
    SELECT RAISE(ABORT, 'Allocation reversals are immutable');
END;

CREATE TRIGGER IF NOT EXISTS TRG_SettlementReceiptSnapshots_Immutable
BEFORE UPDATE OF ReceiptNo,ReceiptType,SourceDocumentId,TargetDocumentId,PartyId,SnapshotJson,SnapshotSha256,LegalTextVersion,SupersedesReceiptId,CreatedAt,CreatedBy
ON SettlementReceiptSnapshots
BEGIN
    SELECT RAISE(ABORT, 'Receipt snapshot content is immutable');
END;
CREATE TRIGGER IF NOT EXISTS TRG_SettlementReceiptSnapshots_NoDelete
BEFORE DELETE ON SettlementReceiptSnapshots
BEGIN
    SELECT RAISE(ABORT, 'Receipt snapshots cannot be deleted');
END;

CREATE TRIGGER IF NOT EXISTS TRG_WorkGroups_CostCenter_Insert
BEFORE INSERT ON WorkGroups
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Work group cost center is not active');
END;
CREATE TRIGGER IF NOT EXISTS TRG_WorkGroups_CostCenter_Update
BEFORE UPDATE OF CostCenterCode ON WorkGroups
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Work group cost center is not active');
END;

CREATE TRIGGER IF NOT EXISTS TRG_ExpenseDocuments_CostCenter_Insert
BEFORE INSERT ON ExpenseDocuments
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Expense cost center is not active');
END;
CREATE TRIGGER IF NOT EXISTS TRG_ExpenseLines_CostCenter_Insert
BEFORE INSERT ON ExpenseLines
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Expense line cost center is not active');
END;
CREATE TRIGGER IF NOT EXISTS TRG_JournalLines_CostCenter_Insert
BEFORE INSERT ON JournalLines
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Journal line cost center is not active');
END;
CREATE TRIGGER IF NOT EXISTS TRG_DailyOverheadDistributions_CostCenter_Insert
BEFORE INSERT ON DailyOverheadDistributions
WHEN NEW.CostCenterCode IS NOT NULL AND TRIM(NEW.CostCenterCode)<>''
 AND NOT EXISTS(SELECT 1 FROM CostCenters c WHERE c.Code=NEW.CostCenterCode AND c.IsActive=1)
BEGIN
    SELECT RAISE(ABORT, 'Overhead distribution cost center is not active');
END;

ALTER TABLE SaleInvoiceCharges ADD COLUMN CostCenterCode TEXT;

CREATE TRIGGER IF NOT EXISTS TRG_SaleInvoiceCharges_CompanyPaidCostCenter_Insert
BEFORE INSERT ON SaleInvoiceCharges
WHEN NEW.Treatment='COMPANY_PAID'
 AND (NEW.CostCenterCode IS NULL OR NOT EXISTS(
   SELECT 1 FROM CostCenters cc WHERE cc.Code=NEW.CostCenterCode AND cc.IsActive=1
 ))
BEGIN
    SELECT RAISE(ABORT,'COMPANY_PAID sale charge requires an active cost center');
END;

CREATE TRIGGER IF NOT EXISTS TRG_SaleInvoiceCharges_CompanyPaidCostCenter_Update
BEFORE UPDATE OF Treatment,CostCenterCode ON SaleInvoiceCharges
WHEN NEW.Treatment='COMPANY_PAID'
 AND (NEW.CostCenterCode IS NULL OR NOT EXISTS(
   SELECT 1 FROM CostCenters cc WHERE cc.Code=NEW.CostCenterCode AND cc.IsActive=1
 ))
BEGIN
    SELECT RAISE(ABORT,'COMPANY_PAID sale charge requires an active cost center');
END;
