using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Mazandasht.Desktop.Services
{
    public sealed class SettlementReceiptSnapshot
    {
        public int ReceiptId { get; set; }
        public string ReceiptNo { get; set; }
        public string ReceiptType { get; set; }
        public string InvoiceType { get; set; }
        public int InvoiceDocumentId { get; set; }
        public string InvoiceNo { get; set; }
        public string InvoiceDate { get; set; }
        public string ReceiptDate { get; set; }
        public int PartyId { get; set; }
        public string PartyCode { get; set; }
        public string PartyName { get; set; }
        public string PartyNationalId { get; set; }
        public string PartyPhone { get; set; }
        public string PartyAddress { get; set; }
        public string SourceWeighTicketNo { get; set; }
        public long BaseAmountRial { get; set; }
        public long DiscountRial { get; set; }
        public long VatRial { get; set; }
        public long CommissionRial { get; set; }
        public long FreightRial { get; set; }
        public long OtherCostsRial { get; set; }
        public long SystemNetRial { get; set; }
        public long DeclaredNetRial { get; set; }
        public long VarianceRial { get; set; }
        public long AgreementDifferenceRial { get; set; }
        public long FinalAmountRial { get; set; }
        public long TotalAllocatedPaymentsRial { get; set; }
        public long ChequesPendingClearanceRial { get; set; }
        public string Notes { get; set; }
        public string AgreementReason { get; set; }
        public string LegalText { get; set; }
        public List<SettlementReceiptLineSnapshot> Lines { get; set; }
        public List<SettlementReceiptPaymentSnapshot> Payments { get; set; }
    }

    public sealed class SettlementReceiptLineSnapshot
    {
        public string ProductName { get; set; }
        public string Grade { get; set; }
        public string TicketNumbers { get; set; }
        public decimal SourceWeightKg { get; set; }
        public decimal AllocatedWeightKg { get; set; }
        public decimal LossPercent { get; set; }
        public decimal PercentageLossKg { get; set; }
        public decimal WasteKg { get; set; }
        public decimal AdditionalLossKg { get; set; }
        public decimal PayableWeightKg { get; set; }
        public decimal SaleableWeightKg { get; set; }
        public decimal UnitRateRial { get; set; }
        public long AmountRial { get; set; }
        public string Notes { get; set; }
    }

    public sealed class SettlementReceiptPaymentSnapshot
    {
        public string ReceiptNo { get; set; }
        public string PaymentDate { get; set; }
        public string PaymentMethod { get; set; }
        public long ReceiptAmountRial { get; set; }
        public long AllocatedAmountRial { get; set; }
        public string Reference { get; set; }
        public string BankName { get; set; }
        public string BankAccountTitle { get; set; }
        public string BankAccountNumber { get; set; }
        public string ChequeNumber { get; set; }
        public string SayadId { get; set; }
        public string ChequeDueDate { get; set; }
        public string ChequeStatus { get; set; }
        public bool IsChequePendingClearance { get; set; }
        public string Notes { get; set; }
    }

    /// <summary>
    /// Creates immutable, hash-verified snapshots of fully settled invoices.
    /// The receipt is a print artifact; the invoice and payment records remain the accounting source of truth.
    /// </summary>
    public static class SettlementReceiptService
    {
        private const string AcceptedChequeStatuses = "'ISSUED','RECEIVED','ENDORSED','DEPOSITED','CLEARED'";
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024 };

        public static SettlementReceiptSnapshot CreateOrLoadFullReceipt(int invoiceDocumentId, string invoiceType)
        {
            if (invoiceDocumentId <= 0) throw new ArgumentOutOfRangeException(nameof(invoiceDocumentId));
            invoiceType = NormalizeInvoiceType(invoiceType);

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                var snapshot = BuildSnapshot(c, tx, invoiceDocumentId, invoiceType);
                if (snapshot.FinalAmountRial < 0)
                    throw new InvalidOperationException("مبلغ نهایی فاکتور نمی‌تواند منفی باشد.");

                long paid;
                long pending;
                long pendingCheque;
                GetSettlementAmounts(c, tx, invoiceDocumentId, out paid, out pending, out pendingCheque);
                var outstanding = checked(snapshot.FinalAmountRial - paid);
                if (outstanding != 0 || pending != 0)
                    throw new InvalidOperationException("رسید تسویه کامل فقط زمانی صادر می‌شود که مانده فاکتور صفر و رسید پرداختِ در انتظار تأیید وجود نداشته باشد. مانده فعلی: "
                        + outstanding.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال؛ پرداخت در انتظار تأیید: "
                        + pending.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال.");

                // A reprint must reproduce the exact previously issued snapshot, not create a new receipt number.
                SettlementReceiptSnapshot existingSnapshot = null;
                using (var existing = new SQLiteCommand(
                    "SELECT Id,SnapshotJson,SnapshotSha256 FROM SettlementReceipts WHERE InvoiceDocumentId=@id AND ReceiptType='FULL' AND Status='ACTIVE' ORDER BY Id DESC LIMIT 1", c, tx))
                {
                    existing.Parameters.AddWithValue("@id", invoiceDocumentId);
                    using (var r = existing.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            var json = Convert.ToString(r["SnapshotJson"], CultureInfo.InvariantCulture);
                            var savedHash = Convert.ToString(r["SnapshotSha256"], CultureInfo.InvariantCulture);
                            if (!string.Equals(savedHash, ComputeSha256(json), StringComparison.OrdinalIgnoreCase))
                                throw new InvalidOperationException("اعتبارسنجی هش رسید ذخیره‌شده ناموفق بود؛ نسخه چاپی دست‌کاری شده یا آسیب دیده است.");
                            existingSnapshot = Serializer.Deserialize<SettlementReceiptSnapshot>(json);
                            if (existingSnapshot == null || existingSnapshot.InvoiceDocumentId != invoiceDocumentId)
                                throw new InvalidOperationException("نسخه ذخیره‌شده رسید معتبر نیست.");
                            existingSnapshot.ReceiptId = Convert.ToInt32(r["Id"], CultureInfo.InvariantCulture);
                        }
                    }
                }
                if (existingSnapshot != null)
                {
                    tx.Commit();
                    return existingSnapshot;
                }

                snapshot.ReceiptType = "FULL";
                snapshot.ReceiptNo = "SET-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                    + "-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
                snapshot.ReceiptDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                snapshot.TotalAllocatedPaymentsRial = paid;
                snapshot.ChequesPendingClearanceRial = pendingCheque;
                snapshot.LegalText = BuildLegalText(snapshot);

                using (var insert = new SQLiteCommand(@"
INSERT INTO SettlementReceipts(ReceiptNo,InvoiceDocumentId,ReceiptType,SnapshotJson,SnapshotSha256,CreatedAt,CreatedBy,Status)
VALUES(@no,@invoice,'FULL','{}','',@createdAt,@createdBy,'ACTIVE');", c, tx))
                {
                    insert.Parameters.AddWithValue("@no", snapshot.ReceiptNo);
                    insert.Parameters.AddWithValue("@invoice", invoiceDocumentId);
                    insert.Parameters.AddWithValue("@createdAt", snapshot.ReceiptDate);
                    insert.Parameters.AddWithValue("@createdBy", Session.UserId);
                    insert.ExecuteNonQuery();
                }
                using (var idCommand = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    snapshot.ReceiptId = Convert.ToInt32(idCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
                var jsonSnapshot = Serializer.Serialize(snapshot);
                var hash = ComputeSha256(jsonSnapshot);
                using (var update = new SQLiteCommand(
                    "UPDATE SettlementReceipts SET SnapshotJson=@json,SnapshotSha256=@hash WHERE Id=@id", c, tx))
                {
                    update.Parameters.AddWithValue("@json", jsonSnapshot);
                    update.Parameters.AddWithValue("@hash", hash);
                    update.Parameters.AddWithValue("@id", snapshot.ReceiptId);
                    update.ExecuteNonQuery();
                }
                tx.Commit();
                return snapshot;
            }
        }

        public static void MarkPrinted(int receiptId)
        {
            if (receiptId <= 0) throw new ArgumentOutOfRangeException(nameof(receiptId));
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربر معتبر نیست.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string printedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("UPDATE SettlementReceipts SET PrintedAt=@printedAt WHERE Id=@id AND Status='ACTIVE'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@printedAt", printedAt);
                    cmd.Parameters.AddWithValue("@id", receiptId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("رسید فعال برای ثبت چاپ پیدا نشد.");
                }
                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'PRINT_FULL_SETTLEMENT_RECEIPT','SettlementReceipt',@id,@t,'Print request submitted to Windows print queue')", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", receiptId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", printedAt);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        public static void VoidReceipt(int receiptId, string reason)
        {
            if (receiptId <= 0) throw new ArgumentOutOfRangeException(nameof(receiptId));
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربر معتبر نیست.");
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("ابطال رسید تسویه فقط برای مدیر مجاز است.");
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("علت ابطال رسید الزامی است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"UPDATE SettlementReceipts
SET Status='VOID',VoidedAt=@t,VoidedBy=@u,VoidReason=@reason
WHERE Id=@id AND Status='ACTIVE'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@t", when);
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@reason", reason.Trim());
                    cmd.Parameters.AddWithValue("@id", receiptId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("رسید فعال برای ابطال پیدا نشد.");
                }
                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'VOID_FULL_SETTLEMENT_RECEIPT','SettlementReceipt',@id,@t,@reason)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", receiptId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", when);
                    cmd.Parameters.AddWithValue("@reason", reason.Trim());
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private static SettlementReceiptSnapshot BuildSnapshot(SQLiteConnection c, SQLiteTransaction tx,
            int invoiceDocumentId, string invoiceType)
        {
            var snapshot = new SettlementReceiptSnapshot
            {
                InvoiceType = invoiceType,
                InvoiceDocumentId = invoiceDocumentId,
                Lines = new List<SettlementReceiptLineSnapshot>(),
                Payments = new List<SettlementReceiptPaymentSnapshot>()
            };

            string headerSql = invoiceType == "PURCHASE" ? @"
SELECT pi.DocumentId,pi.InvoiceNo,pi.InvoiceDate,pi.PartyId,p.Code,p.Name,p.NationalId,p.Phone,p.Address,
       pi.Status,pi.BaseAmountRial,pi.DiscountRial,pi.VatRial,pi.CommissionRial,pi.FreightRial,
       pi.AdditionalCostsRial,pi.FinalAmountRial,pi.AgreementDifferenceRial,pi.AgreementReason,pi.Notes,
       d.DocumentNo,d.Status AS DocumentStatus
FROM PurchaseInvoices pi JOIN Parties p ON p.Id=pi.PartyId JOIN Documents d ON d.Id=pi.DocumentId
WHERE pi.DocumentId=@id;" : @"
SELECT si.DocumentId,si.InvoiceNo,d.DocumentDate,si.PartyId,p.Code,p.Name,p.NationalId,p.Phone,p.Address,
       si.Status,si.GrossSalesRial AS BaseAmountRial,0 AS DiscountRial,0 AS VatRial,si.CommissionRial,si.FreightRial,
       si.OtherDeductionsRial AS AdditionalCostsRial,si.FinalNetRial AS FinalAmountRial,si.AgreementDifferenceRial,
       si.VarianceReason AS AgreementReason,si.Notes,d.DocumentNo,d.Status AS DocumentStatus,
       si.SystemNetRial,COALESCE(si.SellerDeclaredNetRial,0) AS SellerDeclaredNetRial,
       COALESCE(si.VarianceRial,0) AS VarianceRial,si.SourceOutboundWeighTicketId,si.SourceOutboundNetWeightKg,
       COALESCE((SELECT d2.DocumentNo FROM WeighTickets wt JOIN Documents d2 ON d2.Id=wt.DocumentId
                 WHERE wt.DocumentId=si.SourceOutboundWeighTicketId),'') AS SourceWeighTicketNo
FROM SalesInvoices si JOIN Parties p ON p.Id=si.PartyId JOIN Documents d ON d.Id=si.DocumentId
WHERE si.DocumentId=@id;";

            using (var cmd = new SQLiteCommand(headerSql, c, tx))
            {
                cmd.Parameters.AddWithValue("@id", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("فاکتور موردنظر پیدا نشد.");
                    var status = Convert.ToString(r["Status"], CultureInfo.InvariantCulture);
                    var documentStatus = Convert.ToString(r["DocumentStatus"], CultureInfo.InvariantCulture);
                    if (!string.Equals(status, "APPROVED", StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(documentStatus, "APPROVED", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("برای صدور رسید تسویه، فاکتور و سند مبنا باید ابتدا تأیید شده باشند.");

                    snapshot.InvoiceNo = Convert.ToString(r["InvoiceNo"], CultureInfo.InvariantCulture);
                    snapshot.InvoiceDate = Convert.ToString(r[2], CultureInfo.InvariantCulture);
                    snapshot.PartyId = Convert.ToInt32(r["PartyId"], CultureInfo.InvariantCulture);
                    snapshot.PartyCode = Convert.ToString(r["Code"], CultureInfo.InvariantCulture);
                    snapshot.PartyName = Convert.ToString(r["Name"], CultureInfo.InvariantCulture);
                    snapshot.PartyNationalId = Convert.ToString(r["NationalId"], CultureInfo.InvariantCulture);
                    snapshot.PartyPhone = Convert.ToString(r["Phone"], CultureInfo.InvariantCulture);
                    snapshot.PartyAddress = Convert.ToString(r["Address"], CultureInfo.InvariantCulture);
                    snapshot.Notes = Convert.ToString(r["Notes"], CultureInfo.InvariantCulture);
                    snapshot.AgreementReason = Convert.ToString(r["AgreementReason"], CultureInfo.InvariantCulture);
                    snapshot.BaseAmountRial = Convert.ToInt64(r["BaseAmountRial"], CultureInfo.InvariantCulture);
                    snapshot.DiscountRial = Convert.ToInt64(r["DiscountRial"], CultureInfo.InvariantCulture);
                    snapshot.VatRial = Convert.ToInt64(r["VatRial"], CultureInfo.InvariantCulture);
                    snapshot.CommissionRial = Convert.ToInt64(r["CommissionRial"], CultureInfo.InvariantCulture);
                    snapshot.FreightRial = Convert.ToInt64(r["FreightRial"], CultureInfo.InvariantCulture);
                    snapshot.OtherCostsRial = Convert.ToInt64(r["AdditionalCostsRial"], CultureInfo.InvariantCulture);
                    snapshot.FinalAmountRial = Convert.ToInt64(r["FinalAmountRial"], CultureInfo.InvariantCulture);
                    if (invoiceType == "SALES")
                    {
                        snapshot.SystemNetRial = Convert.ToInt64(r["SystemNetRial"], CultureInfo.InvariantCulture);
                        snapshot.DeclaredNetRial = Convert.ToInt64(r["SellerDeclaredNetRial"], CultureInfo.InvariantCulture);
                        snapshot.VarianceRial = Convert.ToInt64(r["VarianceRial"], CultureInfo.InvariantCulture);
                        snapshot.SourceWeighTicketNo = Convert.ToString(r["SourceWeighTicketNo"], CultureInfo.InvariantCulture);
                    }
                }
            }

            string linesSql = invoiceType == "PURCHASE" ? @"
SELECT pil.ProductNameSnapshot,pil.SourceNetWeightKg,pil.LossPercent,pil.PercentageLossKg,
       pil.WasteKg,pil.PayableWeightKg,pil.PurchaseRateRialPerKg,pil.LineAmountRial,pil.Notes,
       COALESCE((SELECT group_concat(d.DocumentNo,', ')
          FROM PurchaseInvoiceLineWeighTickets lwt JOIN Documents d ON d.Id=lwt.WeighTicketDocumentId
          WHERE lwt.InvoiceLineId=pil.Id AND lwt.IsActive=1),'') AS TicketNumbers
FROM PurchaseInvoiceLines pil WHERE pil.InvoiceDocumentId=@id ORDER BY pil.SortOrder,pil.Id;" : @"
SELECT ProductNameSnapshot,GradeSnapshot,AllocatedWeightKg,LossPercent,PercentageLossKg,
       AdditionalLossKg,SaleableWeightKg,SaleRateRialPerKg,LineAmountRial,Notes
FROM SalesInvoiceLines WHERE InvoiceDocumentId=@id ORDER BY SortOrder,Id;";

            using (var cmd = new SQLiteCommand(linesSql, c, tx))
            {
                cmd.Parameters.AddWithValue("@id", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var line = new SettlementReceiptLineSnapshot
                        {
                            ProductName = Convert.ToString(r[0], CultureInfo.InvariantCulture),
                            Notes = Convert.ToString(r["Notes"], CultureInfo.InvariantCulture),
                            AmountRial = Convert.ToInt64(r["LineAmountRial"], CultureInfo.InvariantCulture)
                        };
                        if (invoiceType == "PURCHASE")
                        {
                            line.TicketNumbers = Convert.ToString(r["TicketNumbers"], CultureInfo.InvariantCulture);
                            line.SourceWeightKg = ToDecimal(r["SourceNetWeightKg"]);
                            line.LossPercent = ToDecimal(r["LossPercent"]);
                            line.PercentageLossKg = ToDecimal(r["PercentageLossKg"]);
                            line.WasteKg = ToDecimal(r["WasteKg"]);
                            line.PayableWeightKg = ToDecimal(r["PayableWeightKg"]);
                            line.UnitRateRial = ToDecimal(r["PurchaseRateRialPerKg"]);
                        }
                        else
                        {
                            line.Grade = Convert.ToString(r["GradeSnapshot"], CultureInfo.InvariantCulture);
                            line.AllocatedWeightKg = ToDecimal(r["AllocatedWeightKg"]);
                            line.LossPercent = ToDecimal(r["LossPercent"]);
                            line.PercentageLossKg = ToDecimal(r["PercentageLossKg"]);
                            line.AdditionalLossKg = ToDecimal(r["AdditionalLossKg"]);
                            line.SaleableWeightKg = ToDecimal(r["SaleableWeightKg"]);
                            line.UnitRateRial = ToDecimal(r["SaleRateRialPerKg"]);
                        }
                        snapshot.Lines.Add(line);
                    }
                }
            }

            const string paymentsSql = @"
SELECT pr.ReceiptNo,pr.PaymentDate,pr.PaymentMethod,pr.AmountRial,a.AllocatedAmountRial,
       pr.Reference,pr.Notes,COALESCE(cb.Name,bb.Name,'') AS BankName,
       COALESCE(ba.AccountTitle,'') AS BankAccountTitle,COALESCE(ba.AccountNumber,'') AS BankAccountNumber,
       COALESCE(ch.ChequeNumber,'') AS ChequeNumber,COALESCE(ch.SayadId,'') AS SayadId,
       COALESCE(ch.DueDate,'') AS ChequeDueDate,COALESCE(ch.Status,'') AS ChequeStatus
FROM PaymentReceiptAllocations a
JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
JOIN Documents d ON d.Id=pr.DocumentId
LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
LEFT JOIN Banks cb ON cb.Id=ch.BankId
LEFT JOIN BankAccounts ba ON ba.Id=pr.BankAccountId
LEFT JOIN Banks bb ON bb.Id=ba.BankId
WHERE a.InvoiceDocumentId=@id AND a.Status='ACTIVE' AND pr.Status='APPROVED' AND d.Status='APPROVED'
ORDER BY pr.PaymentDate,pr.DocumentId;";
            using (var cmd = new SQLiteCommand(paymentsSql, c, tx))
            {
                cmd.Parameters.AddWithValue("@id", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var method = Convert.ToString(r["PaymentMethod"], CultureInfo.InvariantCulture);
                        var chequeStatus = Convert.ToString(r["ChequeStatus"], CultureInfo.InvariantCulture);
                        var isCheque = method == "ISSUED_CHEQUE" || method == "RECEIVED_CHEQUE";
                        snapshot.Payments.Add(new SettlementReceiptPaymentSnapshot
                        {
                            ReceiptNo = Convert.ToString(r["ReceiptNo"], CultureInfo.InvariantCulture),
                            PaymentDate = Convert.ToString(r["PaymentDate"], CultureInfo.InvariantCulture),
                            PaymentMethod = method,
                            ReceiptAmountRial = Convert.ToInt64(r["AmountRial"], CultureInfo.InvariantCulture),
                            AllocatedAmountRial = Convert.ToInt64(r["AllocatedAmountRial"], CultureInfo.InvariantCulture),
                            Reference = Convert.ToString(r["Reference"], CultureInfo.InvariantCulture),
                            Notes = Convert.ToString(r["Notes"], CultureInfo.InvariantCulture),
                            BankName = Convert.ToString(r["BankName"], CultureInfo.InvariantCulture),
                            BankAccountTitle = Convert.ToString(r["BankAccountTitle"], CultureInfo.InvariantCulture),
                            BankAccountNumber = Convert.ToString(r["BankAccountNumber"], CultureInfo.InvariantCulture),
                            ChequeNumber = Convert.ToString(r["ChequeNumber"], CultureInfo.InvariantCulture),
                            SayadId = Convert.ToString(r["SayadId"], CultureInfo.InvariantCulture),
                            ChequeDueDate = Convert.ToString(r["ChequeDueDate"], CultureInfo.InvariantCulture),
                            ChequeStatus = chequeStatus,
                            IsChequePendingClearance = isCheque && chequeStatus != "CLEARED",
                        });
                    }
                }
            }

            return snapshot;
        }

        private static void GetSettlementAmounts(SQLiteConnection c, SQLiteTransaction tx, int invoiceDocumentId,
            out long paidRial, out long pendingRial, out long pendingChequeRial)
        {
            string sql = @"
SELECT
 COALESCE(SUM(CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
       AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE') OR ch.Status IN (" + AcceptedChequeStatuses + @"))
       THEN a.AllocatedAmountRial ELSE 0 END),0) AS PaidRial,
 COALESCE(SUM(CASE WHEN pr.Status<>'APPROVED' OR d.Status<>'APPROVED'
       THEN a.AllocatedAmountRial ELSE 0 END),0) AS PendingRial,
 COALESCE(SUM(CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
       AND pr.PaymentMethod='ISSUED_CHEQUE' AND ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED')
       THEN a.AllocatedAmountRial ELSE 0 END),0) AS PendingChequeRial
FROM PaymentReceiptAllocations a
JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
JOIN Documents d ON d.Id=pr.DocumentId
LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
WHERE a.InvoiceDocumentId=@id AND a.Status='ACTIVE';";
            using (var cmd = new SQLiteCommand(sql, c, tx))
            {
                cmd.Parameters.AddWithValue("@id", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) { paidRial = 0; pendingRial = 0; pendingChequeRial = 0; return; }
                    paidRial = Convert.ToInt64(r["PaidRial"], CultureInfo.InvariantCulture);
                    pendingRial = Convert.ToInt64(r["PendingRial"], CultureInfo.InvariantCulture);
                    pendingChequeRial = Convert.ToInt64(r["PendingChequeRial"], CultureInfo.InvariantCulture);
                }
            }
        }

        private static string BuildLegalText(SettlementReceiptSnapshot s)
        {
            var amount = s.FinalAmountRial.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
            var words = PersianNumberToWords(s.FinalAmountRial) + " ریال";
            var chequeClause = s.ChequesPendingClearanceRial > 0
                ? " بخشی از مبلغ از طریق چک‌های مندرج در جدول پرداخت تحویل شده است؛ این رسید دریافت اسناد چک را تأیید می‌کند و به‌تنهایی گواه وصول بانکی چک‌های در انتظار وصول نیست. آثار قانونی عدم وصول یا برگشت چک محفوظ است."
                : string.Empty;
            return "اینجانب " + (s.PartyName ?? "................................") + " به‌عنوان طرف‌حساب این صورت‌حساب، پس از بررسی مشخصات طرفین، شماره و تاریخ فاکتور، شرح کالاها، اوزان، نرخ‌ها، افت و ضایعات، کسورات و جمع مبالغ مندرج در این سند، صحت محاسبات و مفاد صورت‌حساب شماره "
                + (s.InvoiceNo ?? "................") + " را تأیید می‌نمایم. مبلغ نهایی " + amount + " ریال (به حروف: " + words
                + ") را از طریق ریز پرداخت‌های مندرج در این رسید دریافت کرده‌ام و مانده این فاکتور بر مبنای ابزارهای پرداخت پذیرفته‌شده صفر است. اینجانب نسبت به اقلام و محاسبات همین فاکتور ادعای دیگری ندارم و تسویه همین فاکتور را تأیید می‌کنم."
                + chequeClause
                + " این اقرار صرفاً ناظر به فاکتور و پرداخت‌های مشخص‌شده در این رسید است و به سایر حساب‌ها یا اسناد طرفین تسری ندارد.";
        }

        private static string NormalizeInvoiceType(string invoiceType)
        {
            var value = (invoiceType ?? string.Empty).Trim().ToUpperInvariant();
            if (value != "PURCHASE" && value != "SALES")
                throw new ArgumentException("نوع فاکتور باید PURCHASE یا SALES باشد.", nameof(invoiceType));
            return value;
        }

        private static decimal ToDecimal(object value)
        {
            if (value == null || value == DBNull.Value) return 0m;
            decimal result;
            if (decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any,
                CultureInfo.InvariantCulture, out result)) return result;
            return 0m;
        }

        private static string ComputeSha256(string value)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                var builder = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return builder.ToString();
            }
        }

        public static string PersianNumberToWords(long value)
        {
            if (value == 0) return "صفر";
            if (value == long.MinValue) return "منفی " + PersianNumberToWords(long.MaxValue) + " و یک";
            if (value < 0) return "منفی " + PersianNumberToWords(-value);
            string[] scales = { "", "هزار", "میلیون", "میلیارد", "تریلیون", "کوادریلیون", "کوینتیلیون" };
            var parts = new List<string>();
            int scale = 0;
            while (value > 0 && scale < scales.Length)
            {
                int group = (int)(value % 1000);
                if (group > 0)
                {
                    var text = ThreeDigitWords(group);
                    if (!string.IsNullOrEmpty(scales[scale])) text += " " + scales[scale];
                    parts.Insert(0, text);
                }
                value /= 1000;
                scale++;
            }
            return string.Join(" و ", parts);
        }

        private static string ThreeDigitWords(int value)
        {
            string[] units = { "", "یک", "دو", "سه", "چهار", "پنج", "شش", "هفت", "هشت", "نه" };
            string[] teens = { "ده", "یازده", "دوازده", "سیزده", "چهارده", "پانزده", "شانزده", "هفده", "هجده", "نوزده" };
            string[] tens = { "", "", "بیست", "سی", "چهل", "پنجاه", "شصت", "هفتاد", "هشتاد", "نود" };
            string[] hundreds = { "", "یکصد", "دویست", "سیصد", "چهارصد", "پانصد", "ششصد", "هفتصد", "هشتصد", "نهصد" };
            var parts = new List<string>();
            int h = value / 100;
            int rest = value % 100;
            if (h > 0) parts.Add(hundreds[h]);
            if (rest >= 10 && rest <= 19) parts.Add(teens[rest - 10]);
            else
            {
                int t = rest / 10;
                int u = rest % 10;
                if (t > 0) parts.Add(tens[t]);
                if (u > 0) parts.Add(units[u]);
            }
            return string.Join(" و ", parts);
        }
    }
}
