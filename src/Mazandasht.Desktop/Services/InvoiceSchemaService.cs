using System;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Versioned, additive schema migration for purchase, sales and settlement foundations.</summary>
    public static class InvoiceSchemaService
    {
        private const int CurrentVersion = 4;

        public static bool IsCurrent
        {
            get
            {
                using (var c = Database.Open())
                {
                    using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='SchemaMigrations'", c))
                        if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 0) return false;
                    using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM SchemaMigrations WHERE Version=@v", c))
                    {
                        cmd.Parameters.AddWithValue("@v", CurrentVersion);
                        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                    }
                }
            }
        }

        public static string GetMigrationPreview()
        {
            using (var c = Database.Open())
            {
                long parties, documents, tickets;
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties", c)) parties = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Documents", c)) documents = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM WeighTickets", c)) tickets = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                bool hasDirection = ColumnExistsReadOnly(c, "WeighTickets", "Direction");
                long duplicateGroups = 0;
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='SettlementReceipts'", c))
                {
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        using (var dup = new SQLiteCommand(@"SELECT COUNT(*) FROM (
SELECT InvoiceDocumentId FROM SettlementReceipts WHERE ReceiptType='FULL'
GROUP BY InvoiceDocumentId HAVING COUNT(*)>1)", c))
                            duplicateGroups = Convert.ToInt64(dup.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                return "پیش‌نمایش مهاجرت ساختار دیتابیس مازندشت\n\n"
                    + "نسخه مقصد: " + CurrentVersion.ToString(CultureInfo.InvariantCulture) + "\n"
                    + "طرف‌حساب‌ها: " + parties.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + "\n"
                    + "اسناد: " + documents.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + "\n"
                    + "قبض‌های باسکول: " + tickets.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + "\n"
                    + (hasDirection ? "ستون جهت موجود است.\n" : "ستون Direction اضافه می‌شود؛ قبض‌های قدیمی UNCLASSIFIED می‌مانند.\n")
                    + "هیچ فاکتور/پرداختی از داده قدیمی ساخته و هیچ قبضی خودکار ورود/خروج نمی‌شود.\n"
                    + "گروه‌های فاکتور دارای رسید کامل تکراری: " + duplicateGroups.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + "\n"
                    + "در صورت وجود داده، Backup محلی قبل از تغییر ایجاد می‌شود.\n\n"
                    + "مهاجرت افزایشی است و رکوردهای عملیاتی قبلی حذف یا بازنویسی نمی‌شوند.";
            }
        }

        private static bool ColumnExistsReadOnly(SQLiteConnection c, string table, string column)
        {
            using (var cmd = new SQLiteCommand("PRAGMA table_info(" + table + ")", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    if (string.Equals(r["name"].ToString(), column, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Applies additive invoice schema migrations after the base database schema is initialized.</summary>
        public static void Initialize()
        {
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("اعمال مهاجرت ساختار فقط برای مدیر مجاز است.");
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"CREATE TABLE IF NOT EXISTS SchemaMigrations(
Version INTEGER PRIMARY KEY, AppliedAt TEXT NOT NULL, Description TEXT NOT NULL,
BackupPath TEXT NULL, BackupSha256 TEXT NULL)", c))
                cmd.ExecuteNonQuery();

            bool applied;
            bool hasExistingData;
            using (var c = Database.Open())
            {
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM SchemaMigrations WHERE Version=@v", c))
                {
                    cmd.Parameters.AddWithValue("@v", CurrentVersion);
                    applied = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
                }
                if (applied) return;
                using (var cmd = new SQLiteCommand(@"SELECT
(SELECT COUNT(*) FROM AppUsers) +
(SELECT COUNT(*) FROM Parties) +
(SELECT COUNT(*) FROM Documents)", c))
                    hasExistingData = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }

            // Existing installations receive a verified online backup before the additive migration.
            BackupResult backup = hasExistingData ? BackupService.CreateBackup() : null;

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                if (!ColumnExists(c, tx, "WeighTickets", "Direction"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE WeighTickets ADD COLUMN Direction TEXT NOT NULL DEFAULT 'UNCLASSIFIED'", c, tx))
                        cmd.ExecuteNonQuery();
                string sql = @"
CREATE TABLE IF NOT EXISTS BankAccounts(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, BankId INTEGER NOT NULL, AccountTitle TEXT NOT NULL,
 AccountNumber TEXT NULL, CardNumber TEXT NULL, Sheba TEXT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
 CreatedAt TEXT NOT NULL, CreatedBy INTEGER NULL,
 FOREIGN KEY(BankId) REFERENCES Banks(Id), FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE TABLE IF NOT EXISTS Cheques(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Direction TEXT NOT NULL CHECK(Direction IN ('PAYABLE','RECEIVABLE')),
 ChequeNumber TEXT NOT NULL, SayadId TEXT NULL, BankId INTEGER NOT NULL, Branch TEXT NULL,
 IssueDate TEXT NOT NULL, DueDate TEXT NOT NULL, PartyId INTEGER NOT NULL, AmountRial INTEGER NOT NULL CHECK(AmountRial>0),
 Status TEXT NOT NULL DEFAULT 'DRAFT', PaymentReceiptDocumentId INTEGER NULL,
 CreatedAt TEXT NOT NULL, CreatedBy INTEGER NOT NULL, Notes TEXT NULL,
 FOREIGN KEY(BankId) REFERENCES Banks(Id), FOREIGN KEY(PartyId) REFERENCES Parties(Id),
 FOREIGN KEY(PaymentReceiptDocumentId) REFERENCES Documents(Id), FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE UNIQUE INDEX IF NOT EXISTS UX_Cheques_SayadId ON Cheques(SayadId) WHERE SayadId IS NOT NULL AND SayadId<>'';
CREATE INDEX IF NOT EXISTS IX_Cheques_DueDateStatus ON Cheques(DueDate,Status);
CREATE TABLE IF NOT EXISTS PurchaseInvoices(
 DocumentId INTEGER PRIMARY KEY, InvoiceNo TEXT NOT NULL UNIQUE, PartyId INTEGER NOT NULL,
 InvoiceDate TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'DRAFT',
 BaseAmountRawRial TEXT NOT NULL DEFAULT '0', BaseAmountRial INTEGER NOT NULL DEFAULT 0,
 DiscountMode TEXT NULL, DiscountPercent TEXT NULL, DiscountRawRial TEXT NOT NULL DEFAULT '0', DiscountRial INTEGER NOT NULL DEFAULT 0,
 VatMode TEXT NULL, VatPercent TEXT NULL, VatTaxableBaseRial INTEGER NULL, VatRawRial TEXT NOT NULL DEFAULT '0', VatRial INTEGER NOT NULL DEFAULT 0,
 FreightRial INTEGER NOT NULL DEFAULT 0, CommissionRial INTEGER NOT NULL DEFAULT 0, AdditionalCostsRial INTEGER NOT NULL DEFAULT 0,
 CalculatedFinalRawRial TEXT NOT NULL DEFAULT '0', CalculatedFinalRial INTEGER NOT NULL DEFAULT 0,
 AgreedFinalRial INTEGER NULL, FinalAmountRial INTEGER NOT NULL DEFAULT 0, AgreementDifferenceRial INTEGER NOT NULL DEFAULT 0,
 AgreementReason TEXT NULL, Notes TEXT NULL, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, ApprovedBy INTEGER NULL, ApprovedAt TEXT NULL,
 FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(PartyId) REFERENCES Parties(Id), FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
 FOREIGN KEY(ApprovedBy) REFERENCES AppUsers(Id));
CREATE INDEX IF NOT EXISTS IX_PurchaseInvoices_PartyDate ON PurchaseInvoices(PartyId,InvoiceDate);
CREATE INDEX IF NOT EXISTS IX_PurchaseInvoices_StatusDate ON PurchaseInvoices(Status,InvoiceDate);
CREATE TABLE IF NOT EXISTS PurchaseInvoiceLines(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, InvoiceDocumentId INTEGER NOT NULL, ProductId INTEGER NOT NULL,
 ProductNameSnapshot TEXT NOT NULL, SourceNetWeightKg TEXT NOT NULL, LossPercent TEXT NOT NULL DEFAULT '0',
 PercentageLossKg TEXT NOT NULL DEFAULT '0', WasteKg TEXT NOT NULL DEFAULT '0', PayableWeightKg TEXT NOT NULL,
 PurchaseRateRialPerKg TEXT NOT NULL, RawAmountRial TEXT NOT NULL, LineAmountRial INTEGER NOT NULL DEFAULT 0,
 SortOrder INTEGER NOT NULL DEFAULT 0, Notes TEXT NULL,
 FOREIGN KEY(InvoiceDocumentId) REFERENCES PurchaseInvoices(DocumentId) ON DELETE RESTRICT,
 FOREIGN KEY(ProductId) REFERENCES Products(Id));
CREATE INDEX IF NOT EXISTS IX_PurchaseInvoiceLines_Invoice ON PurchaseInvoiceLines(InvoiceDocumentId,SortOrder);
CREATE TABLE IF NOT EXISTS PurchaseInvoiceLineWeighTickets(
 InvoiceLineId INTEGER NOT NULL, WeighTicketDocumentId INTEGER NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
 ReleasedAt TEXT NULL, PRIMARY KEY(InvoiceLineId,WeighTicketDocumentId),
 FOREIGN KEY(InvoiceLineId) REFERENCES PurchaseInvoiceLines(Id) ON DELETE RESTRICT,
 FOREIGN KEY(WeighTicketDocumentId) REFERENCES WeighTickets(DocumentId) ON DELETE RESTRICT);
CREATE UNIQUE INDEX IF NOT EXISTS UX_PurchaseInvoiceWeighTicket_Active
 ON PurchaseInvoiceLineWeighTickets(WeighTicketDocumentId) WHERE IsActive=1;
CREATE TRIGGER IF NOT EXISTS TR_PurchaseInvoiceWeighTicket_Validate
BEFORE INSERT ON PurchaseInvoiceLineWeighTickets
BEGIN
 SELECT CASE WHEN NOT EXISTS(
  SELECT 1 FROM WeighTickets wt
  JOIN Documents wd ON wd.Id=wt.DocumentId
  JOIN PurchaseInvoiceLines pl ON pl.Id=NEW.InvoiceLineId
  JOIN PurchaseInvoices pi ON pi.DocumentId=pl.InvoiceDocumentId
  WHERE wt.DocumentId=NEW.WeighTicketDocumentId
    AND COALESCE(wt.Direction,'UNCLASSIFIED')='INBOUND'
    AND wd.Status='APPROVED' AND wd.PartyId=pi.PartyId
 ) THEN RAISE(ABORT,'Purchase source must be an approved inbound weigh ticket for the same party.') END;
END;
CREATE TABLE IF NOT EXISTS SalesInvoices(
 DocumentId INTEGER PRIMARY KEY, InvoiceNo TEXT NOT NULL UNIQUE, PartyId INTEGER NOT NULL,
 SourceOutboundWeighTicketId INTEGER NOT NULL, SourceOutboundNetWeightKg TEXT NOT NULL,
 AllocatedWeightKg TEXT NOT NULL DEFAULT '0', UnallocatedWeightKg TEXT NOT NULL DEFAULT '0',
 Status TEXT NOT NULL DEFAULT 'DRAFT',
 GrossSalesRawRial TEXT NOT NULL DEFAULT '0', GrossSalesRial INTEGER NOT NULL DEFAULT 0,
 CommissionMode TEXT NOT NULL DEFAULT 'FixedRial', CommissionPercent TEXT NULL, CommissionRawRial TEXT NOT NULL DEFAULT '0',
 CommissionRial INTEGER NOT NULL DEFAULT 0, FreightRial INTEGER NOT NULL DEFAULT 0, OtherDeductionsRial INTEGER NOT NULL DEFAULT 0,
 SystemNetRawRial TEXT NOT NULL DEFAULT '0', SystemNetRial INTEGER NOT NULL DEFAULT 0,
 SellerDeclaredNetRial INTEGER NULL, VarianceRial INTEGER NULL, VariancePercent TEXT NULL,
 VarianceThresholdRial INTEGER NULL, VarianceThresholdPercent TEXT NULL, VarianceReason TEXT NULL,
 AgreedNetRial INTEGER NULL, FinalNetRial INTEGER NOT NULL DEFAULT 0, AgreementDifferenceRial INTEGER NOT NULL DEFAULT 0,
 Notes TEXT NULL, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, ApprovedBy INTEGER NULL, ApprovedAt TEXT NULL,
 FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(PartyId) REFERENCES Parties(Id),
 FOREIGN KEY(SourceOutboundWeighTicketId) REFERENCES WeighTickets(DocumentId),
 FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id), FOREIGN KEY(ApprovedBy) REFERENCES AppUsers(Id));
CREATE UNIQUE INDEX IF NOT EXISTS UX_SalesInvoices_ActiveOutbound
 ON SalesInvoices(SourceOutboundWeighTicketId) WHERE Status NOT IN ('REVERSED','VOID');
CREATE INDEX IF NOT EXISTS IX_SalesInvoices_PartyDate ON SalesInvoices(PartyId,CreatedAt);
CREATE INDEX IF NOT EXISTS IX_SalesInvoices_StatusDate ON SalesInvoices(Status,CreatedAt);
CREATE TRIGGER IF NOT EXISTS TR_SalesInvoice_ValidateOutbound
BEFORE INSERT ON SalesInvoices
BEGIN
 SELECT CASE WHEN NOT EXISTS(
  SELECT 1 FROM WeighTickets wt JOIN Documents wd ON wd.Id=wt.DocumentId
  WHERE wt.DocumentId=NEW.SourceOutboundWeighTicketId
    AND COALESCE(wt.Direction,'UNCLASSIFIED')='OUTBOUND'
    AND wd.Status='APPROVED' AND wd.PartyId=NEW.PartyId
    AND wt.NetKg=NEW.SourceOutboundNetWeightKg
 ) THEN RAISE(ABORT,'Sales invoice source must be one approved outbound weigh ticket for the same seller and weight.') END;
END;
CREATE TABLE IF NOT EXISTS SalesInvoiceLines(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, InvoiceDocumentId INTEGER NOT NULL, ProductId INTEGER NOT NULL,
 ProductNameSnapshot TEXT NOT NULL, GradeSnapshot TEXT NULL, AllocatedWeightKg TEXT NOT NULL,
 LossPercent TEXT NOT NULL DEFAULT '0', PercentageLossKg TEXT NOT NULL DEFAULT '0',
 AdditionalLossKg TEXT NOT NULL DEFAULT '0', SaleableWeightKg TEXT NOT NULL,
 SaleRateRialPerKg TEXT NOT NULL, RawAmountRial TEXT NOT NULL, LineAmountRial INTEGER NOT NULL DEFAULT 0,
 SortOrder INTEGER NOT NULL DEFAULT 0, Notes TEXT NULL,
 FOREIGN KEY(InvoiceDocumentId) REFERENCES SalesInvoices(DocumentId) ON DELETE RESTRICT,
 FOREIGN KEY(ProductId) REFERENCES Products(Id));
CREATE INDEX IF NOT EXISTS IX_SalesInvoiceLines_Invoice ON SalesInvoiceLines(InvoiceDocumentId,SortOrder);
CREATE TABLE IF NOT EXISTS PaymentReceipts(
 DocumentId INTEGER PRIMARY KEY, ReceiptNo TEXT NOT NULL UNIQUE, PartyId INTEGER NOT NULL,
 Direction TEXT NOT NULL CHECK(Direction IN ('OUTGOING','INCOMING')),
 PaymentMethod TEXT NOT NULL CHECK(PaymentMethod IN ('CASH','BANK_TRANSFER','ISSUED_CHEQUE','RECEIVED_CHEQUE')),
 AmountRial INTEGER NOT NULL CHECK(AmountRial>0), PaymentDate TEXT NOT NULL,
 BankAccountId INTEGER NULL, ChequeId INTEGER NULL, Reference TEXT NULL, Notes TEXT NULL,
 Status TEXT NOT NULL DEFAULT 'REVIEW', CreatedAt TEXT NOT NULL, CreatedBy INTEGER NOT NULL,
 FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(PartyId) REFERENCES Parties(Id), FOREIGN KEY(BankAccountId) REFERENCES BankAccounts(Id),
 FOREIGN KEY(ChequeId) REFERENCES Cheques(Id), FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE INDEX IF NOT EXISTS IX_PaymentReceipts_PartyDate ON PaymentReceipts(PartyId,PaymentDate);
CREATE INDEX IF NOT EXISTS IX_PaymentReceipts_Status ON PaymentReceipts(Status);
CREATE TABLE IF NOT EXISTS PaymentReceiptAllocations(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, ReceiptDocumentId INTEGER NOT NULL, InvoiceDocumentId INTEGER NOT NULL,
 AllocatedAmountRial INTEGER NOT NULL CHECK(AllocatedAmountRial>0), Status TEXT NOT NULL DEFAULT 'ACTIVE',
 CreatedAt TEXT NOT NULL, CreatedBy INTEGER NOT NULL, ReversedAt TEXT NULL, ReversedBy INTEGER NULL,
 FOREIGN KEY(ReceiptDocumentId) REFERENCES PaymentReceipts(DocumentId) ON DELETE RESTRICT,
 FOREIGN KEY(InvoiceDocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id), FOREIGN KEY(ReversedBy) REFERENCES AppUsers(Id));
CREATE UNIQUE INDEX IF NOT EXISTS UX_PaymentReceiptAllocation_Active
 ON PaymentReceiptAllocations(ReceiptDocumentId,InvoiceDocumentId) WHERE Status='ACTIVE';
CREATE INDEX IF NOT EXISTS IX_PaymentReceiptAllocations_Invoice
 ON PaymentReceiptAllocations(InvoiceDocumentId,Status);
DROP TRIGGER IF EXISTS TR_PaymentReceiptAllocations_Validate;
CREATE TRIGGER IF NOT EXISTS TR_PaymentReceiptAllocations_Validate
BEFORE INSERT ON PaymentReceiptAllocations
BEGIN
 SELECT CASE WHEN NOT EXISTS(
  SELECT 1 FROM PaymentReceipts pr
  WHERE pr.DocumentId=NEW.ReceiptDocumentId AND (
   (pr.Direction='OUTGOING' AND EXISTS(SELECT 1 FROM PurchaseInvoices pi
     WHERE pi.DocumentId=NEW.InvoiceDocumentId AND pi.PartyId=pr.PartyId AND pi.Status NOT IN ('REVERSED','VOID')))
   OR
   (pr.Direction='OUTGOING' AND EXISTS(SELECT 1 FROM SalesInvoices si
     WHERE si.DocumentId=NEW.InvoiceDocumentId AND si.PartyId=pr.PartyId AND si.Status NOT IN ('REVERSED','VOID')))
  )
 ) THEN RAISE(ABORT,'Receipt direction, party or invoice type does not match allocation.') END;
 SELECT CASE WHEN
  (SELECT COALESCE(SUM(AllocatedAmountRial),0) FROM PaymentReceiptAllocations
   WHERE ReceiptDocumentId=NEW.ReceiptDocumentId AND Status='ACTIVE') + NEW.AllocatedAmountRial
  > (SELECT AmountRial FROM PaymentReceipts WHERE DocumentId=NEW.ReceiptDocumentId)
 THEN RAISE(ABORT,'Receipt allocations cannot exceed receipt amount.') END;
 SELECT CASE WHEN EXISTS(SELECT 1 FROM PurchaseInvoices pi WHERE pi.DocumentId=NEW.InvoiceDocumentId)
  AND (SELECT COALESCE(SUM(AllocatedAmountRial),0) FROM PaymentReceiptAllocations
       WHERE InvoiceDocumentId=NEW.InvoiceDocumentId AND Status='ACTIVE') + NEW.AllocatedAmountRial
      > (SELECT FinalAmountRial FROM PurchaseInvoices WHERE DocumentId=NEW.InvoiceDocumentId)
 THEN RAISE(ABORT,'Invoice allocations cannot exceed purchase invoice final amount.') END;
 SELECT CASE WHEN EXISTS(SELECT 1 FROM SalesInvoices si WHERE si.DocumentId=NEW.InvoiceDocumentId)
  AND (SELECT COALESCE(SUM(AllocatedAmountRial),0) FROM PaymentReceiptAllocations
       WHERE InvoiceDocumentId=NEW.InvoiceDocumentId AND Status='ACTIVE') + NEW.AllocatedAmountRial
      > (SELECT FinalNetRial FROM SalesInvoices WHERE DocumentId=NEW.InvoiceDocumentId)
 THEN RAISE(ABORT,'Invoice allocations cannot exceed sales invoice final net.') END;
END;
CREATE TABLE IF NOT EXISTS SettlementReceipts(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, ReceiptNo TEXT NOT NULL UNIQUE, InvoiceDocumentId INTEGER NOT NULL,
 ReceiptType TEXT NOT NULL CHECK(ReceiptType IN ('PARTIAL','FULL')),
 SnapshotJson TEXT NOT NULL, SnapshotSha256 TEXT NOT NULL, PrintedAt TEXT NULL,
 CreatedAt TEXT NOT NULL, CreatedBy INTEGER NOT NULL, Status TEXT NOT NULL DEFAULT 'ACTIVE',
 VoidedAt TEXT NULL, VoidedBy INTEGER NULL, VoidReason TEXT NULL,
 FOREIGN KEY(InvoiceDocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE INDEX IF NOT EXISTS IX_SettlementReceipts_Invoice ON SettlementReceipts(InvoiceDocumentId,CreatedAt);
";
                using (var cmd = new SQLiteCommand(sql, c, tx)) cmd.ExecuteNonQuery();
                if (!ColumnExists(c, tx, "PurchaseInvoices", "AgreementReason"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE PurchaseInvoices ADD COLUMN AgreementReason TEXT NULL", c, tx))
                        cmd.ExecuteNonQuery();
                if (!ColumnExists(c, tx, "SettlementReceipts", "Status"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE SettlementReceipts ADD COLUMN Status TEXT NOT NULL DEFAULT 'ACTIVE'", c, tx))
                        cmd.ExecuteNonQuery();
                if (!ColumnExists(c, tx, "SettlementReceipts", "VoidedAt"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE SettlementReceipts ADD COLUMN VoidedAt TEXT NULL", c, tx))
                        cmd.ExecuteNonQuery();
                if (!ColumnExists(c, tx, "SettlementReceipts", "VoidedBy"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE SettlementReceipts ADD COLUMN VoidedBy INTEGER NULL", c, tx))
                        cmd.ExecuteNonQuery();
                if (!ColumnExists(c, tx, "SettlementReceipts", "VoidReason"))
                    using (var cmd = new SQLiteCommand("ALTER TABLE SettlementReceipts ADD COLUMN VoidReason TEXT NULL", c, tx))
                        cmd.ExecuteNonQuery();
                long duplicateActiveReceipts;
                using (var cmd = new SQLiteCommand(@"SELECT COUNT(*) FROM (
SELECT InvoiceDocumentId FROM SettlementReceipts WHERE ReceiptType='FULL' AND Status='ACTIVE'
GROUP BY InvoiceDocumentId HAVING COUNT(*)>1)", c, tx))
                    duplicateActiveReceipts = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (duplicateActiveReceipts > 0)
                    throw new InvalidOperationException("برای یک یا چند فاکتور بیش از یک رسید کامل فعال وجود دارد؛ مهاجرت متوقف شد تا مدیر تعارض را بررسی کند.");
                using (var cmd = new SQLiteCommand(@"CREATE UNIQUE INDEX IF NOT EXISTS UX_SettlementReceipts_FullActive
ON SettlementReceipts(InvoiceDocumentId) WHERE ReceiptType='FULL' AND Status='ACTIVE'", c, tx))
                    cmd.ExecuteNonQuery();

                using (var cmd = new SQLiteCommand(@"INSERT INTO SchemaMigrations(Version,AppliedAt,Description,BackupPath,BackupSha256)
VALUES(@v,@t,@d,@p,@h)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@v", CurrentVersion);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@d", "Add explicit purchase agreement reason and retain outgoing seller settlement direction");
                    cmd.Parameters.AddWithValue("@p", backup == null ? (object)DBNull.Value : backup.FilePath);
                    cmd.Parameters.AddWithValue("@h", backup == null ? (object)DBNull.Value : backup.Sha256);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private static bool ColumnExists(SQLiteConnection c, SQLiteTransaction tx, string table, string column)
        {
            using (var cmd = new SQLiteCommand("PRAGMA table_info(" + table + ")", c, tx))
            using (var reader = cmd.ExecuteReader())
                while (reader.Read())
                    if (string.Equals(reader["name"].ToString(), column, StringComparison.OrdinalIgnoreCase))
                        return true;
            return false;
        }
    }
}