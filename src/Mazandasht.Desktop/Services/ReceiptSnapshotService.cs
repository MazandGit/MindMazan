using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace Mazandasht.Desktop.Services
{
    [DataContract]
    public sealed class ReceiptSnapshotItemRow
    {
        [DataMember] public int LineNo { get; set; }
        [DataMember] public string ProductName { get; set; }
        [DataMember] public string GradeName { get; set; }
        [DataMember] public string WeightText { get; set; }
        [DataMember] public int BasketCount { get; set; }
        [DataMember] public string UnitPriceText { get; set; }
        [DataMember] public long AmountRial { get; set; }
    }

    [DataContract]
    public sealed class ReceiptSnapshotPaymentRow
    {
        [DataMember] public int PaymentTransactionId { get; set; }
        [DataMember] public string DocumentNo { get; set; }
        [DataMember] public string Method { get; set; }
        [DataMember] public long PaymentAmountRial { get; set; }
        [DataMember] public long AllocatedAmountRial { get; set; }
        [DataMember] public string ChequeNo { get; set; }
        [DataMember] public string DueDateText { get; set; }
        [DataMember] public string InstrumentStatus { get; set; }
        [DataMember] public string ReferenceNo { get; set; }
    }

    [DataContract]
    public sealed class ReceiptSnapshotAllocationRow
    {
        [DataMember] public string TargetDocumentNo { get; set; }
        [DataMember] public string TargetDocumentType { get; set; }
        [DataMember] public long AllocatedAmountRial { get; set; }
    }

    [DataContract]
    public sealed class ReceiptSnapshotModel
    {
        [DataMember] public string ReceiptNo { get; set; }
        [DataMember] public string ReceiptType { get; set; }
        [DataMember] public string ReceiptTitle { get; set; }
        [DataMember] public string GeneratedAtText { get; set; }
        [DataMember] public string CompanyName { get; set; }
        [DataMember] public string CompanyAddress { get; set; }
        [DataMember] public string CompanyPhone { get; set; }
        [DataMember] public string PartyCode { get; set; }
        [DataMember] public string PartyName { get; set; }
        [DataMember] public string PartyNationalId { get; set; }
        [DataMember] public string PartyPhone { get; set; }
        [DataMember] public string PartyAddress { get; set; }
        [DataMember] public string SourceDocumentNo { get; set; }
        [DataMember] public string SourceDocumentType { get; set; }
        [DataMember] public string DocumentDateText { get; set; }
        [DataMember] public long DocumentAmountRial { get; set; }
        [DataMember] public long TaxAmountRial { get; set; }
        [DataMember] public string TaxTreatment { get; set; }
        [DataMember] public long DiscountAmountRial { get; set; }
        [DataMember] public long OtherAdjustmentsRial { get; set; }
        [DataMember] public long PaymentAmountRial { get; set; }
        [DataMember] public long AllocatedAmountRial { get; set; }
        [DataMember] public long RemainingAmountRial { get; set; }
        [DataMember] public long AvailableCreditRial { get; set; }
        [DataMember] public string SettlementState { get; set; }
        [DataMember] public string LegalTextVersion { get; set; }
        [DataMember] public string LegalText { get; set; }
        [DataMember] public List<ReceiptSnapshotItemRow> Items { get; set; }
        [DataMember] public List<ReceiptSnapshotPaymentRow> Payments { get; set; }
        [DataMember] public List<ReceiptSnapshotAllocationRow> Allocations { get; set; }
        public string SnapshotHash { get; set; }
    }

    public static class ReceiptSnapshotService
    {
        private const string LegalVersion = "2026-12-03-v1";

        public static int CreateInvoiceSettlementSnapshot(int invoiceDocumentId)
        {
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                var model = LoadDocumentPartySnapshot(c, tx, invoiceDocumentId);
                if (model.SourceDocumentType != "PURCHASE_INVOICE" &&
                    model.SourceDocumentType != "SALE_INVOICE_CONSIGNMENT" &&
                    model.SourceDocumentType != "SALE_INVOICE_OUTRIGHT")
                    throw new InvalidOperationException("رسید تسویه فقط برای فاکتور خرید یا فروش صادر می‌شود.");

                model.ReceiptType = "INVOICE_SETTLEMENT";
                model.ReceiptTitle = "صورت‌وضعیت تسویه فاکتور";
                model.Items = LoadInvoiceItems(c, tx, invoiceDocumentId, model.SourceDocumentType);
                model.Payments = LoadInvoicePayments(c, tx, invoiceDocumentId);
                model.Allocations = new List<ReceiptSnapshotAllocationRow>();
                model.AllocatedAmountRial = model.Payments.Sum(x => x.AllocatedAmountRial);
                model.PaymentAmountRial = model.Payments.Sum(x => x.PaymentAmountRial);
                model.RemainingAmountRial = Math.Max(0L, model.DocumentAmountRial - model.AllocatedAmountRial);
                model.AvailableCreditRial = 0;
                model.SettlementState = DetermineInvoiceSettlementState(model);
                model.LegalText = BuildSettlementText(model);
                return SaveSnapshot(c, tx, model, invoiceDocumentId, null);
            }
        }

        public static int CreatePaymentReceiptSnapshot(int paymentTransactionId)
        {
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int documentId;
                using (var cmd = new SQLiteCommand("SELECT DocumentId FROM PaymentTransactions WHERE Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", paymentTransactionId);
                    object value = cmd.ExecuteScalar();
                    if (value == null || value == DBNull.Value) throw new InvalidOperationException("سند پرداخت/دریافت پیدا نشد.");
                    documentId = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
                var model = LoadDocumentPartySnapshot(c, tx, documentId);
                if (model.SourceDocumentType != "PAYMENT_CASH" && model.SourceDocumentType != "PAYMENT_BANK_TRANSFER" &&
                    model.SourceDocumentType != "PAYMENT_CHEQUE" && model.SourceDocumentType != "PAYMENT_OTHER" &&
                    model.SourceDocumentType != "RECEIPT_CASH" && model.SourceDocumentType != "RECEIPT_BANK_TRANSFER" &&
                    model.SourceDocumentType != "RECEIPT_CHEQUE" && model.SourceDocumentType != "RECEIPT_OTHER")
                    throw new InvalidOperationException("نوع سند، رسید پرداخت/دریافت نیست.");

                model.ReceiptType = "PAYMENT_RECEIPT";
                model.ReceiptTitle = model.SourceDocumentType.StartsWith("PAYMENT_", StringComparison.Ordinal)
                    ? "رسید پرداخت وجه" : "رسید دریافت وجه";
                model.Payments = LoadSinglePayment(c, tx, paymentTransactionId);
                model.Allocations = LoadPaymentAllocations(c, tx, paymentTransactionId);
                var payment = model.Payments.First();
                model.PaymentAmountRial = payment.PaymentAmountRial;
                model.AllocatedAmountRial = payment.AllocatedAmountRial;
                model.AvailableCreditRial = Math.Max(0L, payment.PaymentAmountRial - payment.AllocatedAmountRial);
                model.RemainingAmountRial = 0;
                model.SettlementState = payment.Method == "CHEQUE" && payment.InstrumentStatus != "CLEARED"
                    ? "PENDING_CHEQUE_CLEARANCE" : "PAYMENT_RECORDED";
                model.LegalText = BuildPaymentText(model, payment);
                return SaveSnapshot(c, tx, model, documentId, null);
            }
        }

        public static ReceiptSnapshotModel GetSnapshot(int receiptId)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT SnapshotJson,SnapshotSha256,Status FROM SettlementReceiptSnapshots WHERE Id=@id", c))
            {
                cmd.Parameters.AddWithValue("@id", receiptId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("رسید پیدا نشد.");
                    if (r.GetString(2) == "VOIDED") throw new InvalidOperationException("رسید باطل شده و قابل چاپ مجدد نیست.");
                    var model = Deserialize(r.GetString(0));
                    model.SnapshotHash = r.GetString(1);
                    return model;
                }
            }
        }

        public static void MarkPrinted(int receiptId)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"UPDATE SettlementReceiptSnapshots
SET PrintCount=PrintCount+1,LastPrintedAt=@at WHERE Id=@id AND Status<>'VOIDED'", c))
            {
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@id", receiptId);
                if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("ثبت سابقه چاپ رسید انجام نشد.");
            }
        }

        public static void VoidReceipt(int receiptId, string reason)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER")
                throw new UnauthorizedAccessException("ابطال رسید فقط برای مدیر یا سرپرست مجاز است.");
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("علت ابطال رسید الزامی است.");
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"UPDATE SettlementReceiptSnapshots
SET Status='VOIDED',VoidedAt=@at,VoidedBy=@user,VoidReason=@reason
WHERE Id=@id AND Status='ISSUED'", c))
            {
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@reason", reason.Trim());
                cmd.Parameters.AddWithValue("@id", receiptId);
                if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("رسید صادرشده پیدا نشد یا قبلاً ابطال/جایگزین شده است.");
            }
        }

        private static ReceiptSnapshotModel LoadDocumentPartySnapshot(SQLiteConnection c, SQLiteTransaction tx, int documentId)
        {
            var model = new ReceiptSnapshotModel {
                Items = new List<ReceiptSnapshotItemRow>(),
                Payments = new List<ReceiptSnapshotPaymentRow>(),
                Allocations = new List<ReceiptSnapshotAllocationRow>(),
                LegalTextVersion = LegalVersion,
                GeneratedAtText = DateFormattingService.ToPersianDateTime(DateTime.Now.ToString("o", CultureInfo.InvariantCulture)),
                CompanyName = GetSetting(c, tx, "Company.Name"),
                CompanyAddress = GetSetting(c, tx, "Company.Address"),
                CompanyPhone = GetSetting(c, tx, "Company.Phone")
            };
            using (var cmd = new SQLiteCommand(@"SELECT d.DocumentNo,d.DocumentType,d.DocumentDate,d.Status,d.PartyId,d.AmountRial,
p.Code,p.Name,COALESCE(p.NationalId,''),COALESCE(p.Phone,''),COALESCE(p.Address,'')
FROM Documents d JOIN Parties p ON p.Id=d.PartyId WHERE d.Id=@id", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("سند مرجع یا طرف حساب پیدا نشد.");
                    string status = r.GetString(3);
                    if (status != "APPROVED" && status != "POSTED")
                        throw new InvalidOperationException("برای سند تأییدنشده رسید قطعی صادر نمی‌شود.");
                    model.SourceDocumentNo = r.GetString(0);
                    model.SourceDocumentType = r.GetString(1);
                    model.DocumentDateText = DateFormattingService.ToPersianDateTime(r.GetString(2));
                    model.DocumentAmountRial = r.GetInt64(5);
                    model.PartyCode = r.GetString(6);
                    model.PartyName = r.GetString(7);
                    model.PartyNationalId = r.GetString(8);
                    model.PartyPhone = r.GetString(9);
                    model.PartyAddress = r.GetString(10);
                }
            }
            if (model.SourceDocumentType == "PURCHASE_INVOICE")
            {
                using (var cmd = new SQLiteCommand("SELECT VatRial,DiscountRial,OtherAdjustmentsRial FROM PurchaseInvoices WHERE DocumentId=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d", documentId);
                    using (var r = cmd.ExecuteReader())
                        if (r.Read()) { model.TaxAmountRial=r.GetInt64(0); model.DiscountAmountRial=r.GetInt64(1); model.OtherAdjustmentsRial=r.GetInt64(2); model.TaxTreatment="PURCHASE"; }
                }
            }
            else if (model.SourceDocumentType.StartsWith("SALE_INVOICE_", StringComparison.Ordinal))
            {
                using (var cmd = new SQLiteCommand("SELECT VatRial,VatTreatment FROM SaleInvoices WHERE DocumentId=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d", documentId);
                    using (var r = cmd.ExecuteReader())
                        if (r.Read()) { model.TaxAmountRial=r.GetInt64(0); model.TaxTreatment=r.GetString(1); }
                }
            }
            return model;
        }

        private static List<ReceiptSnapshotItemRow> LoadInvoiceItems(SQLiteConnection c, SQLiteTransaction tx, int documentId, string documentType)
        {
            var rows = new List<ReceiptSnapshotItemRow>();
            string sql = documentType == "PURCHASE_INVOICE"
                ? @"SELECT l.LineNo,p.Name,COALESCE(g.Title,''),l.PayableKg,l.BasketCount,l.UnitPriceRial,l.LineAmountRial
FROM PurchaseInvoiceLines l JOIN PurchaseInvoices i ON i.Id=l.PurchaseInvoiceId
JOIN Products p ON p.Id=l.ProductId LEFT JOIN ProductGrades g ON g.Id=l.ProductGradeId
WHERE i.DocumentId=@doc ORDER BY l.LineNo"
                : @"SELECT l.LineNo,p.Name,COALESCE(g.Title,''),l.SaleableKg,l.BasketCount,l.UnitPriceRial,l.SystemCalculatedAmountRial
FROM SaleInvoiceLines l JOIN SaleInvoices i ON i.Id=l.SaleInvoiceId
JOIN Products p ON p.Id=l.ProductId LEFT JOIN ProductGrades g ON g.Id=l.ProductGradeId
WHERE i.DocumentId=@doc ORDER BY l.LineNo";
            using (var cmd = new SQLiteCommand(sql, c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new ReceiptSnapshotItemRow {
                        LineNo=r.GetInt32(0), ProductName=r.GetString(1), GradeName=r.GetString(2),
                        WeightText=r.GetString(3), BasketCount=r.GetInt32(4), UnitPriceText=r.GetString(5), AmountRial=r.GetInt64(6)
                    });
            }
            return rows;
        }

        private static List<ReceiptSnapshotPaymentRow> LoadInvoicePayments(SQLiteConnection c, SQLiteTransaction tx, int invoiceDocumentId)
        {
            var rows = new List<ReceiptSnapshotPaymentRow>();
            using (var cmd = new SQLiteCommand(@"SELECT p.Id,pd.DocumentNo,p.Method,p.AmountRial,
COALESCE(SUM(a.AllocatedAmountRial),0),COALESCE(p.ChequeNo,''),COALESCE(p.DueDate,''),COALESCE(p.InstrumentStatus,''),COALESCE(p.ReferenceNo,'')
FROM InvoicePaymentAllocations a JOIN PaymentTransactions p ON p.Id=a.PaymentTransactionId
JOIN Documents pd ON pd.Id=p.DocumentId
WHERE a.TargetDocumentId=@invoice AND pd.Status IN ('APPROVED','POSTED')
GROUP BY p.Id,pd.DocumentNo,p.Method,p.AmountRial,p.ChequeNo,p.DueDate,p.InstrumentStatus,p.ReferenceNo
ORDER BY pd.DocumentDate,p.Id", c, tx))
            {
                cmd.Parameters.AddWithValue("@invoice", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        int paymentId = r.GetInt32(0);
                        string method = r.GetString(2);
                        string instrumentStatus = method == "CHEQUE" ? GetChequeStatus(c, tx, paymentId, r.GetString(7)) : r.GetString(7);
                        rows.Add(new ReceiptSnapshotPaymentRow {
                            PaymentTransactionId=paymentId, DocumentNo=r.GetString(1), Method=method,
                            PaymentAmountRial=r.GetInt64(3), AllocatedAmountRial=r.GetInt64(4),
                            ChequeNo=r.GetString(5), DueDateText=FormatDate(r.GetString(6)),
                            InstrumentStatus=instrumentStatus, ReferenceNo=r.GetString(8)
                        });
                    }
            }
            return rows;
        }

        private static List<ReceiptSnapshotPaymentRow> LoadSinglePayment(SQLiteConnection c, SQLiteTransaction tx, int paymentId)
        {
            var rows = new List<ReceiptSnapshotPaymentRow>();
            using (var cmd = new SQLiteCommand(@"SELECT p.Id,d.DocumentNo,p.Method,p.AmountRial,COALESCE(p.ChequeNo,''),COALESCE(p.DueDate,''),
COALESCE(p.InstrumentStatus,''),COALESCE(p.ReferenceNo,''),COALESCE(SUM(a.AllocatedAmountRial),0)
FROM PaymentTransactions p JOIN Documents d ON d.Id=p.DocumentId
LEFT JOIN InvoicePaymentAllocations a ON a.PaymentTransactionId=p.Id
WHERE p.Id=@id AND d.Status IN ('APPROVED','POSTED')
GROUP BY p.Id,d.DocumentNo,p.Method,p.AmountRial,p.ChequeNo,p.DueDate,p.InstrumentStatus,p.ReferenceNo", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", paymentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("سند پرداخت/دریافت تأییدشده یا ثبت‌شده پیدا نشد.");
                    string method = r.GetString(2);
                    string status = method == "CHEQUE" ? GetChequeStatus(c, tx, paymentId, r.GetString(6)) : r.GetString(6);
                    rows.Add(new ReceiptSnapshotPaymentRow {
                        PaymentTransactionId=r.GetInt32(0), DocumentNo=r.GetString(1), Method=method,
                        PaymentAmountRial=r.GetInt64(3), ChequeNo=r.GetString(4), DueDateText=FormatDate(r.GetString(5)),
                        InstrumentStatus=status, ReferenceNo=r.GetString(7), AllocatedAmountRial=r.GetInt64(8)
                    });
                }
            }
            return rows;
        }

        private static List<ReceiptSnapshotAllocationRow> LoadPaymentAllocations(SQLiteConnection c, SQLiteTransaction tx, int paymentId)
        {
            var rows = new List<ReceiptSnapshotAllocationRow>();
            using (var cmd = new SQLiteCommand(@"SELECT d.DocumentNo,d.DocumentType,a.AllocatedAmountRial
FROM InvoicePaymentAllocations a JOIN Documents d ON d.Id=a.TargetDocumentId
WHERE a.PaymentTransactionId=@id ORDER BY d.DocumentDate,d.Id", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", paymentId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new ReceiptSnapshotAllocationRow {
                        TargetDocumentNo=r.GetString(0), TargetDocumentType=r.GetString(1), AllocatedAmountRial=r.GetInt64(2)
                    });
            }
            return rows;
        }

        private static string GetChequeStatus(SQLiteConnection c, SQLiteTransaction tx, int paymentId, string fallback)
        {
            using (var cmd = new SQLiteCommand(@"SELECT COALESCE(
(SELECT e.EventType FROM ChequeEvents e JOIN ChequeRegister q ON q.Id=e.ChequeId
 WHERE q.SourcePaymentId=@id ORDER BY e.EventAt DESC,e.Id DESC LIMIT 1),
(SELECT q.InstrumentStatus FROM ChequeRegister q WHERE q.SourcePaymentId=@id ORDER BY q.Id DESC LIMIT 1),
@fallback)", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", paymentId);
                cmd.Parameters.AddWithValue("@fallback", fallback ?? "");
                return Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static int SaveSnapshot(SQLiteConnection c, SQLiteTransaction tx, ReceiptSnapshotModel model, int sourceDocumentId, int? targetDocumentId)
        {
            model.ReceiptNo = NextReceiptNo(c, tx, DateTime.Now);
            model.LegalTextVersion = LegalVersion;
            string json = Serialize(model);
            string hash = Sha256(json);
            using (var cmd = new SQLiteCommand(@"INSERT INTO SettlementReceiptSnapshots
(ReceiptNo,ReceiptType,SourceDocumentId,TargetDocumentId,PartyId,SnapshotJson,SnapshotSha256,LegalTextVersion,Status,CreatedAt,CreatedBy)
VALUES(@no,@type,@source,@target,(SELECT PartyId FROM Documents WHERE Id=@source),@json,@hash,@version,'ISSUED',@at,@user)", c, tx))
            {
                cmd.Parameters.AddWithValue("@no", model.ReceiptNo);
                cmd.Parameters.AddWithValue("@type", model.ReceiptType);
                cmd.Parameters.AddWithValue("@source", sourceDocumentId);
                cmd.Parameters.AddWithValue("@target", targetDocumentId.HasValue ? (object)targetDocumentId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@json", json);
                cmd.Parameters.AddWithValue("@hash", hash);
                cmd.Parameters.AddWithValue("@version", LegalVersion);
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.ExecuteNonQuery();
            }
            int id = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
            model.SnapshotHash = hash;
            tx.Commit();
            return id;
        }

        private static string NextReceiptNo(SQLiteConnection c, SQLiteTransaction tx, DateTime date)
        {
            int year = new PersianCalendar().GetYear(date);
            string key = "RECEIPT:" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@key,0)", c, tx))
            { cmd.Parameters.AddWithValue("@key", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@key", c, tx))
            { cmd.Parameters.AddWithValue("@key", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@key", c, tx))
            {
                cmd.Parameters.AddWithValue("@key", key);
                return "RC-" + year.ToString(CultureInfo.InvariantCulture) + "-" +
                    Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture).ToString("D6", CultureInfo.InvariantCulture);
            }
        }

        private static string GetSetting(SQLiteConnection c, SQLiteTransaction tx, string key)
        {
            using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@key", c, tx))
            {
                cmd.Parameters.AddWithValue("@key", key);
                return Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) ?? "";
            }
        }

        private static string DetermineInvoiceSettlementState(ReceiptSnapshotModel model)
        {
            if (model.RemainingAmountRial > 0) return model.AllocatedAmountRial > 0 ? "PARTIAL" : "UNPAID";
            if (model.Payments.Any(x => x.Method == "CHEQUE" && x.InstrumentStatus != "CLEARED"))
                return "PENDING_CHEQUE_CLEARANCE";
            return "SETTLED_FINAL";
        }

        private static string BuildSettlementText(ReceiptSnapshotModel model)
        {
            string tax = model.TaxAmountRial > 0 ? " مالیات/عوارض ثبت‌شده: " + FormatRial(model.TaxAmountRial) + " ریال." : "";
            string pending = model.SettlementState == "PENDING_CHEQUE_CLEARANCE"
                ? " بخشی از تسویه از طریق چک در انتظار وصول/پاس است و تا ثبت رویداد قطعی، تسویه نقدی قطعی تلقی نمی‌شود." : "";
            return "این صورت‌وضعیت Snapshot مستقل از فاکتور و پرداخت‌های ثبت‌شده در تاریخ صدور است. مبلغ فاکتور " +
                FormatRial(model.DocumentAmountRial) + " ریال؛ مجموع تخصیص معتبر " + FormatRial(model.AllocatedAmountRial) +
                " ریال؛ مانده " + FormatRial(model.RemainingAmountRial) + " ریال." + tax + pending +
                " تغییرات بعدی اسناد مرجع، محتوای این رسید را تغییر نمی‌دهد. این متن نمونه عملیاتی است و پیش از استفاده رسمی باید توسط حسابدار و مشاور حقوقی شرکت بازبینی شود.";
        }

        private static string BuildPaymentText(ReceiptSnapshotModel model, ReceiptSnapshotPaymentRow payment)
        {
            string instrument = payment.Method == "CHEQUE"
                ? " چک شماره " + payment.ChequeNo + " با سررسید " + payment.DueDateText + " و وضعیت " + payment.InstrumentStatus + " ثبت شده است."
                : "";
            return "مبلغ " + FormatRial(payment.PaymentAmountRial) + " ریال از طرف " + model.PartyName +
                " به‌عنوان " + (model.ReceiptTitle.Contains("پرداخت") ? "پرداخت" : "دریافت") +
                " در سند " + payment.DocumentNo + " ثبت گردید. مبلغ تخصیص‌یافته " +
                FormatRial(payment.AllocatedAmountRial) + " ریال و اعتبار تخصیص‌نیافته " +
                FormatRial(model.AvailableCreditRial) + " ریال است." + instrument +
                " ثبت رسید به‌تنهایی به معنی وصول قطعی چک یا تأیید قطعی انتقال بانکی نیست. متن حقوقی نمونه است و باید پیش از استفاده رسمی بازبینی شود.";
        }

        private static string FormatDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            DateTime date;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date)
                ? DateFormattingService.ToPersianDateTime(date.ToString("o", CultureInfo.InvariantCulture)) : value;
        }

        private static string FormatRial(long value)
        {
            return value.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
        }

        private static string Serialize(ReceiptSnapshotModel model)
        {
            var serializer = new DataContractJsonSerializer(typeof(ReceiptSnapshotModel));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, model);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static ReceiptSnapshotModel Deserialize(string json)
        {
            var serializer = new DataContractJsonSerializer(typeof(ReceiptSnapshotModel));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (ReceiptSnapshotModel)serializer.ReadObject(stream);
        }

        private static string Sha256(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
    }
}