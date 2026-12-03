using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    /// <summary>One invoice allocation for a payment receipt.</summary>
    public sealed class PaymentReceiptAllocationInput
    {
        /// <summary>Gets or sets invoice document identifier.</summary>
        public int InvoiceDocumentId { get; set; }
        /// <summary>Gets or sets allocated whole-Rial amount.</summary>
        public long AllocatedAmountRial { get; set; }
    }

    /// <summary>Cheque fields required when a payment receipt uses an issued or received cheque.</summary>
    public sealed class ChequeDraftInput
    {
        /// <summary>Gets or sets cheque number.</summary>
        public string ChequeNumber { get; set; }
        /// <summary>Gets or sets optional Sayad identifier.</summary>
        public string SayadId { get; set; }
        /// <summary>Gets or sets bank identifier.</summary>
        public int BankId { get; set; }
        /// <summary>Gets or sets branch.</summary>
        public string Branch { get; set; }
        /// <summary>Gets or sets issue date.</summary>
        public DateTime IssueDate { get; set; }
        /// <summary>Gets or sets due date.</summary>
        public DateTime DueDate { get; set; }
    }

    /// <summary>Draft payment receipt command; allocations may be partial or spread across invoices.</summary>
    public sealed class PaymentReceiptDraftCommand
    {
        /// <summary>Gets or sets the counterparty.</summary>
        public int PartyId { get; set; }
        /// <summary>Gets or sets OUTGOING (we pay the party) or INCOMING (the party pays us).</summary>
        public string Direction { get; set; }
        /// <summary>Gets or sets CASH, BANK_TRANSFER, ISSUED_CHEQUE or RECEIVED_CHEQUE.</summary>
        public string PaymentMethod { get; set; }
        /// <summary>Gets or sets receipt amount in whole Rial.</summary>
        public long AmountRial { get; set; }
        /// <summary>Gets or sets payment date.</summary>
        public DateTime PaymentDate { get; set; }
        /// <summary>Gets or sets bank account identifier for bank transfers.</summary>
        public int? BankAccountId { get; set; }
        /// <summary>Gets or sets cheque details for cheque methods.</summary>
        public ChequeDraftInput Cheque { get; set; }
        /// <summary>Gets or sets optional reference/trace number.</summary>
        public string Reference { get; set; }
        /// <summary>Gets or sets notes.</summary>
        public string Notes { get; set; }
        /// <summary>Gets or sets explicit allocations. Unallocated remainder remains party credit.</summary>
        public IList<PaymentReceiptAllocationInput> Allocations { get; set; }
    }

    /// <summary>Identifier returned after a payment receipt draft is created.</summary>
    public sealed class PaymentReceiptCreateResult
    {
        /// <summary>Gets or sets receipt document identifier.</summary>
        public int DocumentId { get; set; }
        /// <summary>Gets or sets receipt number.</summary>
        public string ReceiptNo { get; set; }
        /// <summary>Gets or sets optional cheque identifier.</summary>
        public int? ChequeId { get; set; }
        /// <summary>Gets or sets the amount not allocated to invoices.</summary>
        public long UnallocatedAmountRial { get; set; }
    }

    /// <summary>Open invoice that can receive an allocation from a party payment receipt.</summary>
    public sealed class PaymentReceiptInvoiceOption
    {
        public int InvoiceDocumentId { get; set; }
        public string InvoiceNo { get; set; }
        public string InvoiceType { get; set; }
        public string InvoiceTypeLabel { get; set; }
        public string InvoiceDate { get; set; }
        public string Status { get; set; }
        public string StatusLabel { get; set; }
        public long InvoiceAmountRial { get; set; }
        public long ApprovedPaidRial { get; set; }
        public long PendingReceiptRial { get; set; }
        public long OutstandingRial { get; set; }
        public long AllocatableRial { get; set; }
        public string AllocationRialText { get; set; }
    }

    /// <summary>Derived invoice balance; approved cheque instruments count as accepted settlement but remain separately uncleared.</summary>
    public sealed class InvoiceBalanceSummary
    {
        /// <summary>Gets or sets invoice final amount.</summary>
        public long InvoiceAmountRial { get; set; }
        /// <summary>Gets or sets amount allocated by approved, accepted receipts.</summary>
        public long ApprovedPaidRial { get; set; }
        /// <summary>Gets or sets amount allocated by receipts awaiting approval.</summary>
        public long PendingReceiptRial { get; set; }
        /// <summary>Gets or sets outstanding amount after approved accepted payments.</summary>
        public long OutstandingRial { get; set; }
        /// <summary>Gets or sets accepted cheque allocations that are not yet cleared by the bank.</summary>
        public long AcceptedChequePendingClearanceRial { get; set; }
        /// <summary>Gets or sets approved unallocated receipt credit for the same party and direction.</summary>
        public long UnallocatedPartyCreditRial { get; set; }
        /// <summary>Gets or sets whether the invoice is fully allocated to approved accepted payments.</summary>
        public bool IsFullySettled { get; set; }
    }

    /// <summary>Active bank account option for payment entry.</summary>
    public sealed class BankAccountOption
    {
        /// <summary>Gets or sets account identifier.</summary>
        public int Id { get; set; }
        /// <summary>Gets or sets display label.</summary>
        public string DisplayName { get; set; }
    }

    /// <summary>Payment receipt allocated to a specific invoice.</summary>
    public sealed class InvoicePaymentRow
    {
        /// <summary>Gets or sets receipt document identifier.</summary>
        public int DocumentId { get; set; }
        /// <summary>Gets or sets receipt number.</summary>
        public string ReceiptNo { get; set; }
        /// <summary>Gets or sets payment method.</summary>
        public string PaymentMethod { get; set; }
        /// <summary>Gets or sets receipt amount.</summary>
        public long AmountRial { get; set; }
        /// <summary>Gets or sets amount allocated to this invoice.</summary>
        public long AllocatedAmountRial { get; set; }
        /// <summary>Gets or sets payment date.</summary>
        public string PaymentDate { get; set; }
        /// <summary>Gets or sets raw receipt approval status.</summary>
        public string Status { get; set; }
        public string StatusLabel { get; set; }
        /// <summary>Gets or sets cheque number when applicable.</summary>
        public string ChequeNumber { get; set; }
        /// <summary>Gets or sets cheque due date when applicable.</summary>
        public string ChequeDueDate { get; set; }
        /// <summary>Gets or sets raw cheque lifecycle status when applicable.</summary>
        public string ChequeStatus { get; set; }
        public string ChequeStatusLabel { get; set; }
    }

    /// <summary>Creates auditable payment receipts and calculates invoice balances from active allocations.</summary>
    public static class PaymentReceiptService
    {
        /// <summary>
        /// Lists the party's draft, review and approved invoices that still have allocatable outgoing balance.
        /// Approved and pending allocations are subtracted separately to prevent duplicate allocation.
        /// </summary>
        public static List<PaymentReceiptInvoiceOption> GetOpenInvoicesForParty(int partyId)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            const string sql = @"
WITH PayAgg AS (
 SELECT a.InvoiceDocumentId,
  SUM(CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
       AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE')
            OR ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED','CLEARED'))
       THEN a.AllocatedAmountRial ELSE 0 END) AS PaidRial,
  SUM(CASE WHEN pr.Status<>'APPROVED' OR d.Status<>'APPROVED'
       THEN a.AllocatedAmountRial ELSE 0 END) AS PendingRial
 FROM PaymentReceiptAllocations a
 JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
 JOIN Documents d ON d.Id=pr.DocumentId
 LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
 WHERE a.Status='ACTIVE' AND pr.PartyId=@party AND pr.Direction='OUTGOING'
 GROUP BY a.InvoiceDocumentId
),
Invoices AS (
 SELECT pi.DocumentId,pi.InvoiceNo,'PURCHASE' AS InvoiceType,d.DocumentDate AS InvoiceDate,
        pi.Status,pi.FinalAmountRial AS InvoiceAmount
 FROM PurchaseInvoices pi JOIN Documents d ON d.Id=pi.DocumentId
 WHERE pi.PartyId=@party AND pi.Status IN ('DRAFT','REVIEW','APPROVED') AND d.Status<>'VOID'
 UNION ALL
 SELECT si.DocumentId,si.InvoiceNo,'SALES' AS InvoiceType,d.DocumentDate AS InvoiceDate,
        si.Status,si.FinalNetRial AS InvoiceAmount
 FROM SalesInvoices si JOIN Documents d ON d.Id=si.DocumentId
 WHERE si.PartyId=@party AND si.Status IN ('DRAFT','REVIEW','APPROVED') AND d.Status<>'VOID'
)
SELECT i.DocumentId,i.InvoiceNo,i.InvoiceType,i.InvoiceDate,i.Status,i.InvoiceAmount,
       COALESCE(p.PaidRial,0) AS PaidRial,COALESCE(p.PendingRial,0) AS PendingRial,
       MAX(0,i.InvoiceAmount-COALESCE(p.PaidRial,0)) AS OutstandingRial,
       MAX(0,i.InvoiceAmount-COALESCE(p.PaidRial,0)-COALESCE(p.PendingRial,0)) AS AllocatableRial
FROM Invoices i LEFT JOIN PayAgg p ON p.InvoiceDocumentId=i.DocumentId
WHERE i.InvoiceAmount-COALESCE(p.PaidRial,0)-COALESCE(p.PendingRial,0)>0
ORDER BY i.InvoiceDate,i.InvoiceNo";
            var rows = new List<PaymentReceiptInvoiceOption>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string type = r.GetString(2);
                        string status = r.GetString(4);
                        rows.Add(new PaymentReceiptInvoiceOption
                        {
                            InvoiceDocumentId = r.GetInt32(0),
                            InvoiceNo = r.GetString(1),
                            InvoiceType = type,
                            InvoiceTypeLabel = type == "PURCHASE" ? "خرید" : "فروش بارفروش",
                            InvoiceDate = r.IsDBNull(3) ? "" : r.GetString(3),
                            Status = status,
                            StatusLabel = status == "APPROVED" ? "تأییدشده" : status == "REVIEW" ? "در صف بررسی" : "پیش‌نویس",
                            InvoiceAmountRial = r.GetInt64(5),
                            ApprovedPaidRial = r.GetInt64(6),
                            PendingReceiptRial = r.GetInt64(7),
                            OutstandingRial = r.GetInt64(8),
                            AllocatableRial = r.GetInt64(9),
                            AllocationRialText = "0"
                        });
                    }
                }
            }
            return rows;
        }

        /// <summary>Returns active local bank accounts; no cloud service is required.</summary>
        public static List<BankAccountOption> GetActiveBankAccounts()
        {
            var rows = new List<BankAccountOption>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT a.Id,b.Name,a.AccountTitle,a.AccountNumber
FROM BankAccounts a JOIN Banks b ON b.Id=a.BankId
WHERE a.IsActive=1 AND b.IsActive=1 ORDER BY b.Name,a.AccountTitle", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string account = r.IsDBNull(3) ? "" : r.GetString(3);
                    string suffix = account.Length > 4 ? account.Substring(account.Length - 4) : account;
                    rows.Add(new BankAccountOption
                    {
                        Id = r.GetInt32(0),
                        DisplayName = r.GetString(1) + " • " + r.GetString(2) + (suffix.Length == 0 ? "" : " • ****" + suffix)
                    });
                }
            return rows;
        }

        /// <summary>Returns purchase and sales invoices for a party with current balance and allocatable amount.</summary>
        public static List<PaymentReceiptInvoiceOption> GetPartyInvoices(int partyId, string direction)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            string normalizedDirection = (direction ?? "").Trim().ToUpperInvariant();
            if (normalizedDirection != "OUTGOING")
                throw new ArgumentException("در این فرم فقط پرداخت خروجی به طرف‌حساب پشتیبانی می‌شود.");

            var source = new List<PaymentReceiptInvoiceOption>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT pi.DocumentId,d.DocumentNo,d.DocumentDate,d.Status,
pi.FinalAmountRial,'PURCHASE'
FROM PurchaseInvoices pi JOIN Documents d ON d.Id=pi.DocumentId
WHERE pi.PartyId=@party AND d.Status IN ('DRAFT','REVIEW','APPROVED')
UNION ALL
SELECT si.DocumentId,d.DocumentNo,d.DocumentDate,d.Status,
si.FinalNetRial,'SALES'
FROM SalesInvoices si JOIN Documents d ON d.Id=si.DocumentId
WHERE si.PartyId=@party AND d.Status IN ('DRAFT','REVIEW','APPROVED')
ORDER BY 3,1", c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        source.Add(new PaymentReceiptInvoiceOption
                        {
                            InvoiceDocumentId = r.GetInt32(0),
                            InvoiceNo = r.GetString(1),
                            InvoiceDate = DateFormattingService.ToPersianDateTime(r.GetString(2)),
                            Status = r.GetString(3),
                            StatusLabel = ReceiptStatusText(r.GetString(3)),
                            InvoiceAmountRial = r.GetInt64(4),
                            InvoiceType = r.GetString(5),
                            InvoiceTypeLabel = r.GetString(5) == "PURCHASE" ? "خرید" : "فروش",
                            AllocationRialText = "0"
                        });
            }

            foreach (var option in source)
            {
                var balance = GetInvoiceBalance(option.InvoiceDocumentId);
                option.ApprovedPaidRial = balance.ApprovedPaidRial;
                option.PendingReceiptRial = balance.PendingReceiptRial;
                option.OutstandingRial = balance.OutstandingRial;
                option.AllocatableRial = Math.Max(0L, balance.OutstandingRial - balance.PendingReceiptRial);
            }
            return source;
        }

        private static string PaymentMethodText(string value)
        {
            switch (value)
            {
                case "CASH": return "نقدی";
                case "BANK_TRANSFER": return "انتقال بانکی";
                case "ISSUED_CHEQUE": return "چک صادره";
                case "RECEIVED_CHEQUE": return "چک دریافتی";
                default: return value;
            }
        }
        private static string ReceiptStatusText(string value)
        {
            switch (value)
            {
                case "DRAFT": return "پیش‌نویس";
                case "REVIEW": return "در انتظار تأیید";
                case "APPROVED": return "تأیید شده";
                case "VOID": return "باطل";
                default: return value;
            }
        }
        private static string ChequeStatusText(string value)
        {
            switch (value)
            {
                case "ISSUED": return "صادرشده";
                case "RECEIVED": return "دریافت‌شده";
                case "DEPOSITED": return "واگذار‌شده";
                case "ENDORSED": return "ظهرنویسی‌شده";
                case "CLEARED": return "پاس‌شده";
                case "BOUNCED": return "برگشتی";
                default: return value;
            }
        }

        /// <summary>Returns receipt rows allocated to one invoice, including cheque lifecycle state.</summary>
        public static List<InvoicePaymentRow> GetInvoiceReceipts(int invoiceDocumentId)
        {
            if (invoiceDocumentId <= 0) throw new ArgumentOutOfRangeException(nameof(invoiceDocumentId));
            var rows = new List<InvoicePaymentRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT pr.DocumentId,pr.ReceiptNo,pr.PaymentMethod,pr.AmountRial,
a.AllocatedAmountRial,pr.PaymentDate,pr.Status,COALESCE(ch.ChequeNumber,''),COALESCE(ch.DueDate,''),COALESCE(ch.Status,'')
FROM PaymentReceiptAllocations a
JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
WHERE a.InvoiceDocumentId=@invoice AND a.Status='ACTIVE'
ORDER BY pr.PaymentDate,pr.DocumentId", c))
            {
                cmd.Parameters.AddWithValue("@invoice", invoiceDocumentId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        rows.Add(new InvoicePaymentRow
                        {
                            DocumentId = r.GetInt32(0), ReceiptNo = r.GetString(1),
                            PaymentMethod = PaymentMethodText(r.GetString(2)), AmountRial = r.GetInt64(3),
                            AllocatedAmountRial = r.GetInt64(4),
                            PaymentDate = DateFormattingService.ToPersianDateTime(r.GetString(5)),
                            Status = r.GetString(6), StatusLabel = ReceiptStatusText(r.GetString(6)),
                            ChequeNumber = r.GetString(7),
                            ChequeDueDate = string.IsNullOrEmpty(r.GetString(8)) ? "" : DateFormattingService.ToPersianDateTime(r.GetString(8)),
                            ChequeStatus = r.GetString(9), ChequeStatusLabel = ChequeStatusText(r.GetString(9))
                        });
            }
            return rows;
        }

        /// <summary>Creates a draft receipt and its explicit allocations in one SQLite transaction.</summary>
        public static PaymentReceiptCreateResult CreateDraft(PaymentReceiptDraftCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (command.PartyId <= 0) throw new ArgumentOutOfRangeException(nameof(command.PartyId));
            if (command.AmountRial <= 0) throw new ArgumentOutOfRangeException(nameof(command.AmountRial));
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربر معتبر نیست.");

            string direction = (command.Direction ?? "").Trim().ToUpperInvariant();
            string method = (command.PaymentMethod ?? "").Trim().ToUpperInvariant();
            ValidateMethod(direction, method, command);
            var allocations = command.Allocations ?? new List<PaymentReceiptAllocationInput>();
            if (allocations.Any(x => x == null || x.InvoiceDocumentId <= 0 || x.AllocatedAmountRial <= 0))
                throw new ArgumentException("ردیف تخصیص رسید معتبر نیست.");
            if (allocations.Select(x => x.InvoiceDocumentId).Distinct().Count() != allocations.Count)
                throw new InvalidOperationException("یک فاکتور در یک رسید بیش از یک بار تخصیص داده شده است.");
            long allocatedTotal = allocations.Aggregate(0L, (sum, x) => checked(sum + x.AllocatedAmountRial));
            if (allocatedTotal > command.AmountRial)
                throw new InvalidOperationException("جمع تخصیص‌ها از مبلغ رسید بیشتر است.");

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureActiveParty(c, tx, command.PartyId);
                if (method == "BANK_TRANSFER") EnsureActiveBankAccount(c, tx, command.BankAccountId.Value);
                if (command.Cheque != null) EnsureActiveBank(c, tx, command.Cheque.BankId);

                string receiptNo = NextReceiptNumber(c, tx, command.PaymentDate);
                int documentId = InsertReceiptDocument(c, tx, receiptNo, command);
                int? chequeId = null;
                if (method == "ISSUED_CHEQUE" || method == "RECEIVED_CHEQUE")
                    chequeId = InsertCheque(c, tx, documentId, command, direction);

                using (var cmd = new SQLiteCommand(@"INSERT INTO PaymentReceipts(
DocumentId,ReceiptNo,PartyId,Direction,PaymentMethod,AmountRial,PaymentDate,BankAccountId,ChequeId,
Reference,Notes,Status,CreatedAt,CreatedBy)
VALUES(@id,@no,@party,@direction,@method,@amount,@date,@account,@cheque,@reference,@notes,'DRAFT',@created,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    cmd.Parameters.AddWithValue("@no", receiptNo);
                    cmd.Parameters.AddWithValue("@party", command.PartyId);
                    cmd.Parameters.AddWithValue("@direction", direction);
                    cmd.Parameters.AddWithValue("@method", method);
                    cmd.Parameters.AddWithValue("@amount", command.AmountRial);
                    cmd.Parameters.AddWithValue("@date", command.PaymentDate.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@account", command.BankAccountId.HasValue ? (object)command.BankAccountId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@cheque", chequeId.HasValue ? (object)chequeId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@reference", command.Reference ?? "");
                    cmd.Parameters.AddWithValue("@notes", command.Notes ?? "");
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }

                foreach (var allocation in allocations)
                {
                    using (var cmd = new SQLiteCommand(@"INSERT INTO PaymentReceiptAllocations(
ReceiptDocumentId,InvoiceDocumentId,AllocatedAmountRial,Status,CreatedAt,CreatedBy)
VALUES(@receipt,@invoice,@amount,'ACTIVE',@created,@user)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@receipt", documentId);
                        cmd.Parameters.AddWithValue("@invoice", allocation.InvoiceDocumentId);
                        cmd.Parameters.AddWithValue("@amount", allocation.AllocatedAmountRial);
                        cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@user", Session.UserId);
                        cmd.ExecuteNonQuery();
                    }
                }

                WriteAudit(c, tx, "CREATE_DRAFT", documentId, "Payment receipt " + receiptNo + "; explicit allocations=" + allocations.Count);
                tx.Commit();
                return new PaymentReceiptCreateResult
                {
                    DocumentId = documentId, ReceiptNo = receiptNo, ChequeId = chequeId,
                    UnallocatedAmountRial = command.AmountRial - allocatedTotal
                };
            }
        }

        /// <summary>Submits a payment receipt draft to manager review.</summary>
        public static void SubmitDraft(int documentId)
        {
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("UPDATE PaymentReceipts SET Status='REVIEW' WHERE DocumentId=@id AND Status='DRAFT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("پیش‌نویس رسید پیدا نشد.");
                }
                using (var cmd = new SQLiteCommand("UPDATE Documents SET Status='REVIEW' WHERE Id=@id AND DocumentType='PAYMENT_RECEIPT' AND Status='DRAFT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سند رسید با وضعیت پیش‌نویس هماهنگ نیست.");
                }
                WriteAudit(c, tx, "SUBMIT_REVIEW", documentId, "Payment receipt submitted for manager review");
                tx.Commit();
            }
        }

        /// <summary>Approves a payment receipt. Cheques become issued/received, not bank-cleared.</summary>
        public static void Approve(int documentId)
        {
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("تأیید رسید فقط با مدیر یا مدیر اصلی مجاز است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string method;
                string direction;
                using (var cmd = new SQLiteCommand("SELECT PaymentMethod,Direction FROM PaymentReceipts WHERE DocumentId=@id AND Status='REVIEW'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("رسید در صف بررسی نیست.");
                        method = r.GetString(0);
                        direction = r.GetString(1);
                    }
                }
                using (var cmd = new SQLiteCommand(@"SELECT COUNT(*) FROM PaymentReceiptAllocations a
LEFT JOIN PurchaseInvoices pi ON pi.DocumentId=a.InvoiceDocumentId
LEFT JOIN SalesInvoices si ON si.DocumentId=a.InvoiceDocumentId
WHERE a.ReceiptDocumentId=@id AND a.Status='ACTIVE'
AND ((pi.DocumentId IS NOT NULL AND pi.Status<>'APPROVED')
 OR (si.DocumentId IS NOT NULL AND si.Status<>'APPROVED'))", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                        throw new InvalidOperationException("ابتدا فاکتورهای تخصیص‌یافته باید توسط مدیر تأیید شوند؛ سپس رسید پرداخت تأیید می‌شود.");
                }
                using (var cmd = new SQLiteCommand("UPDATE PaymentReceipts SET Status='APPROVED' WHERE DocumentId=@id AND Status='REVIEW'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("وضعیت رسید تغییر کرده است.");
                }
                using (var cmd = new SQLiteCommand(@"UPDATE Documents SET Status='APPROVED',ApprovedBy=@u,ApprovedAt=@t
WHERE Id=@id AND Status='REVIEW' AND DocumentType='PAYMENT_RECEIPT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سند عمومی رسید در صف بررسی نیست.");
                }
                if (method == "ISSUED_CHEQUE" || method == "RECEIVED_CHEQUE")
                {
                    string chequeStatus = direction == "OUTGOING" ? "ISSUED" : "RECEIVED";
                    using (var cmd = new SQLiteCommand("UPDATE Cheques SET Status=@status WHERE PaymentReceiptDocumentId=@id AND Status='DRAFT'", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@status", chequeStatus);
                        cmd.Parameters.AddWithValue("@id", documentId);
                        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سند چک مرتبط پیدا نشد.");
                    }
                }
                WriteAudit(c, tx, "APPROVE", documentId, "Receipt accepted; cheque lifecycle remains separately tracked");
                tx.Commit();
            }
        }

        /// <summary>Returns invoice balance from approved allocations; pending receipts are reported separately.</summary>
        public static InvoiceBalanceSummary GetInvoiceBalance(int invoiceDocumentId)
        {
            if (invoiceDocumentId <= 0) throw new ArgumentOutOfRangeException(nameof(invoiceDocumentId));
            long invoiceAmount;
            int partyId;
            string direction;
            using (var c = Database.Open())
            {
                using (var cmd = new SQLiteCommand(@"SELECT PartyId,FinalAmountRial,'OUTGOING' FROM PurchaseInvoices WHERE DocumentId=@id
UNION ALL SELECT PartyId,FinalNetRial,'OUTGOING' FROM SalesInvoices WHERE DocumentId=@id", c))
                {
                    cmd.Parameters.AddWithValue("@id", invoiceDocumentId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("فاکتور خرید یا فروش پیدا نشد.");
                        partyId = r.GetInt32(0);
                        invoiceAmount = r.GetInt64(1);
                        direction = r.GetString(2);
                    }
                }

                long approvedPaid = SumAllocations(c, invoiceDocumentId,
                    "pr.Status='APPROVED' AND d.Status='APPROVED' AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE') OR ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED','CLEARED'))");
                long pending = SumAllocations(c, invoiceDocumentId, "pr.Status<>'APPROVED'");
                long pendingCheque = SumAllocations(c, invoiceDocumentId,
                    "pr.Status='APPROVED' AND pr.PaymentMethod IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE') AND ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED')");
                long credit = GetUnallocatedCredit(c, partyId, direction);
                long outstanding = Math.Max(0L, invoiceAmount - approvedPaid);
                return new InvoiceBalanceSummary
                {
                    InvoiceAmountRial = invoiceAmount, ApprovedPaidRial = approvedPaid,
                    PendingReceiptRial = pending, OutstandingRial = outstanding,
                    AcceptedChequePendingClearanceRial = pendingCheque,
                    UnallocatedPartyCreditRial = credit,
                    IsFullySettled = outstanding == 0L && pending == 0L
                };
            }
        }

        private static long SumAllocations(SQLiteConnection c, int invoiceDocumentId, string predicate)
        {
            using (var cmd = new SQLiteCommand(@"SELECT COALESCE(SUM(a.AllocatedAmountRial),0)
FROM PaymentReceiptAllocations a
JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
JOIN Documents d ON d.Id=pr.DocumentId
LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
WHERE a.InvoiceDocumentId=@invoice AND a.Status='ACTIVE' AND " + predicate, c))
            {
                cmd.Parameters.AddWithValue("@invoice", invoiceDocumentId);
                return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static long GetUnallocatedCredit(SQLiteConnection c, int partyId, string direction)
        {
            using (var cmd = new SQLiteCommand(@"SELECT COALESCE(SUM(pr.AmountRial-COALESCE(a.Allocated,0)),0)
FROM PaymentReceipts pr
JOIN Documents d ON d.Id=pr.DocumentId
LEFT JOIN (SELECT ReceiptDocumentId,SUM(AllocatedAmountRial) AS Allocated
 FROM PaymentReceiptAllocations WHERE Status='ACTIVE' GROUP BY ReceiptDocumentId) a
 ON a.ReceiptDocumentId=pr.DocumentId
WHERE pr.PartyId=@party AND pr.Direction=@direction AND pr.Status='APPROVED'
AND d.Status='APPROVED'", c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static void ValidateMethod(string direction, string method, PaymentReceiptDraftCommand command)
        {
            if (direction != "OUTGOING" && direction != "INCOMING")
                throw new ArgumentException("جهت رسید باید OUTGOING یا INCOMING باشد.");
            if (method != "CASH" && method != "BANK_TRANSFER" && method != "ISSUED_CHEQUE" && method != "RECEIVED_CHEQUE")
                throw new ArgumentException("روش پرداخت معتبر نیست.");
            if (direction == "OUTGOING" && method == "RECEIVED_CHEQUE")
                throw new InvalidOperationException("برای پرداخت به فروشنده از چک صادره استفاده کنید.");
            if (direction == "INCOMING" && method == "ISSUED_CHEQUE")
                throw new InvalidOperationException("برای دریافت از مشتری از چک دریافتی استفاده کنید.");
            if (method == "BANK_TRANSFER" && !command.BankAccountId.HasValue)
                throw new ArgumentException("برای انتقال بانکی، حساب بانکی مقصد/مبدأ را انتخاب کنید.");
            if ((method == "ISSUED_CHEQUE" || method == "RECEIVED_CHEQUE") && command.Cheque == null)
                throw new ArgumentException("مشخصات چک الزامی است.");
            if (command.Cheque != null)
            {
                if (string.IsNullOrWhiteSpace(command.Cheque.ChequeNumber) || command.Cheque.BankId <= 0)
                    throw new ArgumentException("شماره چک و بانک الزامی است.");
                if (command.Cheque.DueDate.Date < command.Cheque.IssueDate.Date)
                    throw new ArgumentException("سررسید چک نمی‌تواند قبل از تاریخ صدور باشد.");
            }
        }

        private static void EnsureActiveParty(SQLiteConnection c, SQLiteTransaction tx, int partyId)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", partyId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("طرف حساب فعال پیدا نشد.");
            }
        }

        private static void EnsureActiveBank(SQLiteConnection c, SQLiteTransaction tx, int bankId)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Banks WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", bankId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("بانک فعال پیدا نشد.");
            }
        }

        private static void EnsureActiveBankAccount(SQLiteConnection c, SQLiteTransaction tx, int accountId)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM BankAccounts WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", accountId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("حساب بانکی فعال پیدا نشد.");
            }
        }

        private static int InsertReceiptDocument(SQLiteConnection c, SQLiteTransaction tx, string number, PaymentReceiptDraftCommand command)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO Documents(
DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,'PAYMENT_RECEIPT',@date,'DRAFT',@party,@amount,@notes,@user,@created,@key)", c, tx))
            {
                cmd.Parameters.AddWithValue("@no", number);
                cmd.Parameters.AddWithValue("@date", command.PaymentDate.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party", command.PartyId);
                cmd.Parameters.AddWithValue("@amount", command.AmountRial);
                cmd.Parameters.AddWithValue("@notes", command.Notes ?? "");
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static int InsertCheque(SQLiteConnection c, SQLiteTransaction tx, int receiptDocumentId,
            PaymentReceiptDraftCommand command, string direction)
        {
            var cheque = command.Cheque;
            string chequeDirection = direction == "OUTGOING" ? "PAYABLE" : "RECEIVABLE";
            using (var cmd = new SQLiteCommand(@"INSERT INTO Cheques(
Direction,ChequeNumber,SayadId,BankId,Branch,IssueDate,DueDate,PartyId,AmountRial,Status,
PaymentReceiptDocumentId,CreatedAt,CreatedBy,Notes)
VALUES(@direction,@number,@sayad,@bank,@branch,@issue,@due,@party,@amount,'DRAFT',@receipt,@created,@user,@notes)", c, tx))
            {
                cmd.Parameters.AddWithValue("@direction", chequeDirection);
                cmd.Parameters.AddWithValue("@number", cheque.ChequeNumber.Trim());
                cmd.Parameters.AddWithValue("@sayad", cheque.SayadId ?? "");
                cmd.Parameters.AddWithValue("@bank", cheque.BankId);
                cmd.Parameters.AddWithValue("@branch", cheque.Branch ?? "");
                cmd.Parameters.AddWithValue("@issue", cheque.IssueDate.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@due", cheque.DueDate.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party", command.PartyId);
                cmd.Parameters.AddWithValue("@amount", command.AmountRial);
                cmd.Parameters.AddWithValue("@receipt", receiptDocumentId);
                cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@notes", command.Notes ?? "");
                cmd.ExecuteNonQuery();
            }
            using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static string NextReceiptNumber(SQLiteConnection c, SQLiteTransaction tx, DateTime date)
        {
            int year = new PersianCalendar().GetYear(date);
            string key = "DOC:PAYMENT_RECEIPT:" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            long seq;
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); seq = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
            return "RCP-" + year.ToString(CultureInfo.InvariantCulture) + "-" + seq.ToString("D6", CultureInfo.InvariantCulture);
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, string action, int id, string detail)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'PaymentReceipt',@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId);
                cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", detail ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}