using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class PaymentAllocationLineInput
    {
        public int TargetDocumentId { get; set; }
        public long AmountRial { get; set; }
    }

    public sealed class PaymentCreateInput
    {
        public int PartyId { get; set; }
        public string Direction { get; set; }
        public string Method { get; set; }
        public long AmountRial { get; set; }
        public DateTime PaymentAt { get; set; }
        public int? BankAccountId { get; set; }
        public string ChequeNo { get; set; }
        public DateTime? DueDate { get; set; }
        public string ReferenceNo { get; set; }
        public string Description { get; set; }
        public IList<PaymentAllocationLineInput> Allocations { get; set; }
    }

    public sealed class PaymentCreationResult
    {
        public int DocumentId { get; set; }
        public int PaymentTransactionId { get; set; }
        public string DocumentNo { get; set; }
        public long AmountRial { get; set; }
        public long AllocatedRial { get; set; }
        public long UnallocatedCreditRial { get; set; }
        public string Status { get; set; }
    }

    public sealed class PaymentInvoiceAllocationRow
    {
        public int DocumentId { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentType { get; set; }
        public string DocumentDate { get; set; }
        public string Status { get; set; }
        public long AmountRial { get; set; }
        public long ApprovedAllocatedRial { get; set; }
        public long PendingAllocatedRial { get; set; }
        public long RemainingRial { get; set; }
        public long AllocationAmountRial { get; set; }
        public bool Selected { get; set; }
    }

    public sealed class PaymentCreditRow
    {
        public int PaymentTransactionId { get; set; }
        public int DocumentId { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentDate { get; set; }
        public string Direction { get; set; }
        public string Method { get; set; }
        public string Status { get; set; }
        public long AmountRial { get; set; }
        public long AllocatedRial { get; set; }
        public long AvailableRial { get; set; }
    }

    public sealed class PartyAccountSummary
    {
        public long PayableRial { get; set; }
        public long ReceivableRial { get; set; }
        public long UnallocatedPaymentCreditRial { get; set; }
        public long UnallocatedReceiptCreditRial { get; set; }
    }

    public static class PaymentAllocationService
    {
        private static readonly string[] Methods = { "CASH", "BANK_TRANSFER", "CHEQUE", "OTHER" };

        public static IList<PaymentInvoiceAllocationRow> GetPartyInvoices(int partyId, string direction)
        {
            ValidateDirection(direction);
            if (partyId <= 0) throw new ArgumentException("طرف حساب معتبر نیست.");
            var rows = new List<PaymentInvoiceAllocationRow>();
            string types = direction == "PAYMENT"
                ? "'PURCHASE_INVOICE'"
                : "'SALE_INVOICE_CONSIGNMENT','SALE_INVOICE_OUTRIGHT'";
            string sql = @"
SELECT d.Id,d.DocumentNo,d.DocumentType,d.DocumentDate,d.Status,d.AmountRial,
COALESCE((
    SELECT SUM(a.AllocatedAmountRial - COALESCE((
        SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id
    ),0))
    FROM InvoicePaymentAllocations a
    JOIN PaymentTransactions p ON p.Id=a.PaymentTransactionId
    JOIN Documents pd ON pd.Id=p.DocumentId
    WHERE a.TargetDocumentId=d.Id AND p.PaymentDirection=@direction AND pd.Status IN ('APPROVED','POSTED')
),0) AS ApprovedAllocated,
COALESCE((
    SELECT SUM(a.AllocatedAmountRial)
    FROM InvoicePaymentAllocations a
    JOIN PaymentTransactions p ON p.Id=a.PaymentTransactionId
    JOIN Documents pd ON pd.Id=p.DocumentId
    WHERE a.TargetDocumentId=d.Id AND p.PaymentDirection=@direction AND pd.Status NOT IN ('APPROVED','POSTED','VOIDED')
),0) AS PendingAllocated
FROM Documents d
WHERE d.PartyId=@party AND d.Status IN ('APPROVED','POSTED') AND d.DocumentType IN (" + types + @")
ORDER BY d.DocumentDate DESC,d.Id DESC";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        long amount = r.GetInt64(5);
                        long approved = r.IsDBNull(6) ? 0L : Convert.ToInt64(r.GetValue(6), CultureInfo.InvariantCulture);
                        long pending = r.IsDBNull(7) ? 0L : Convert.ToInt64(r.GetValue(7), CultureInfo.InvariantCulture);
                        rows.Add(new PaymentInvoiceAllocationRow {
                            DocumentId = r.GetInt32(0),
                            DocumentNo = r.GetString(1),
                            DocumentType = r.GetString(2),
                            DocumentDate = r.GetString(3),
                            Status = r.GetString(4),
                            AmountRial = amount,
                            ApprovedAllocatedRial = approved,
                            PendingAllocatedRial = pending,
                            RemainingRial = Math.Max(0L, amount - approved - pending)
                        });
                    }
                }
            }
            return rows;
        }

        public static IList<PaymentCreditRow> GetAvailableCredits(int partyId, string direction)
        {
            ValidateDirection(direction);
            if (partyId <= 0) throw new ArgumentException("طرف حساب معتبر نیست.");
            return GetPayments(partyId, direction, true).Where(x => x.AvailableRial > 0).ToList();
        }

        public static IList<PaymentCreditRow> GetPaymentHistory(int partyId, string direction)
        {
            ValidateDirection(direction);
            if (partyId <= 0) throw new ArgumentException("طرف حساب معتبر نیست.");
            return GetPayments(partyId, direction, false);
        }

        public static PartyAccountSummary GetPartySummary(int partyId)
        {
            if (partyId <= 0) throw new ArgumentException("طرف حساب معتبر نیست.");
            var payable = GetPartyInvoices(partyId, "PAYMENT");
            var receivable = GetPartyInvoices(partyId, "RECEIPT");
            var paymentCredits = GetAvailableCredits(partyId, "PAYMENT");
            var receiptCredits = GetAvailableCredits(partyId, "RECEIPT");
            return new PartyAccountSummary {
                PayableRial = payable.Sum(x => x.RemainingRial),
                ReceivableRial = receivable.Sum(x => x.RemainingRial),
                UnallocatedPaymentCreditRial = paymentCredits.Sum(x => x.AvailableRial),
                UnallocatedReceiptCreditRial = receiptCredits.Sum(x => x.AvailableRial)
            };
        }

        public static PaymentCreationResult CreatePaymentAndAllocate(PaymentCreateInput input)
        {
            ValidateInput(input);
            var allocations = (input.Allocations ?? new List<PaymentAllocationLineInput>()).ToList();
            if (allocations.Any(x => x == null || x.TargetDocumentId <= 0 || x.AmountRial <= 0))
                throw new ArgumentException("ردیف تخصیص باید سند مقصد و مبلغ مثبت داشته باشد.");
            if (allocations.GroupBy(x => x.TargetDocumentId).Any(g => g.Count() > 1))
                throw new ArgumentException("برای هر فاکتور فقط یک ردیف تخصیص در هر پرداخت مجاز است.");
            long allocated = allocations.Aggregate(0L, (sum, x) => checked(sum + x.AmountRial));
            if (allocated > input.AmountRial)
                throw new InvalidOperationException("جمع تخصیص‌ها از مبلغ پرداخت/دریافت بیشتر است.");

            DateTime paymentAt = input.PaymentAt == DateTime.MinValue ? DateTime.Now : input.PaymentAt;
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureActiveParty(c, tx, input.PartyId);
                string bankCode = null;
                if (input.Method == "BANK_TRANSFER" || input.Method == "CHEQUE")
                    bankCode = GetBankCode(c, tx, input.BankAccountId.Value);

                string prefix = input.Direction == "PAYMENT" ? "PAYMENT_" : "RECEIPT_";
                string documentType = prefix + input.Method;
                int year = new PersianCalendar().GetYear(paymentAt);
                string documentNo = NextDocumentNo(c, tx, documentType, year);
                int documentId = InsertDocument(c, tx, documentNo, documentType, paymentAt,
                    input.PartyId, input.AmountRial, input.Description);

                using (var cmd = new SQLiteCommand(@"
INSERT INTO PaymentTransactions
(DocumentId,PartyId,PaymentDirection,Method,AmountRial,BankCode,ChequeNo,DueDate,InstrumentStatus,ReferenceNo,Description)
VALUES(@doc,@party,@direction,@method,@amount,@bank,@cheque,@due,@status,@reference,@description)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@doc", documentId);
                    cmd.Parameters.AddWithValue("@party", input.PartyId);
                    cmd.Parameters.AddWithValue("@direction", input.Direction);
                    cmd.Parameters.AddWithValue("@method", input.Method);
                    cmd.Parameters.AddWithValue("@amount", input.AmountRial);
                    cmd.Parameters.AddWithValue("@bank", string.IsNullOrWhiteSpace(bankCode) ? (object)DBNull.Value : bankCode);
                    cmd.Parameters.AddWithValue("@cheque", string.IsNullOrWhiteSpace(input.ChequeNo) ? (object)DBNull.Value : input.ChequeNo.Trim());
                    cmd.Parameters.AddWithValue("@due", input.DueDate.HasValue ? (object)input.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
                    cmd.Parameters.AddWithValue("@status", input.Method == "CHEQUE" ? "ISSUED" : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@reference", string.IsNullOrWhiteSpace(input.ReferenceNo) ? (object)DBNull.Value : input.ReferenceNo.Trim());
                    cmd.Parameters.AddWithValue("@description", input.Description ?? "");
                    cmd.ExecuteNonQuery();
                }
                int paymentId = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);

                if (input.Method == "BANK_TRANSFER")
                {
                    using (var cmd = new SQLiteCommand(@"
INSERT INTO BankTransactions
(DocumentId,BankAccountId,PartyId,Direction,AmountRial,TransactionAt,PaymentTransactionId,Description)
VALUES(@doc,@bank,@party,@direction,@amount,@at,@payment,@description)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@doc", documentId);
                        cmd.Parameters.AddWithValue("@bank", input.BankAccountId.Value);
                        cmd.Parameters.AddWithValue("@party", input.PartyId);
                        cmd.Parameters.AddWithValue("@direction", input.Direction == "PAYMENT" ? "OUT" : "IN");
                        cmd.Parameters.AddWithValue("@amount", input.AmountRial);
                        cmd.Parameters.AddWithValue("@at", paymentAt.ToString("o", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@payment", paymentId);
                        cmd.Parameters.AddWithValue("@description", input.Description ?? "");
                        cmd.ExecuteNonQuery();
                    }
                }
                else if (input.Method == "CHEQUE")
                {
                    string chequeDirection = input.Direction == "PAYMENT" ? "PAYABLE" : "RECEIVABLE";
                    using (var cmd = new SQLiteCommand(@"
INSERT INTO ChequeRegister
(ChequeNo,BankCode,Direction,PartyId,AmountRial,IssueDate,DueDate,InstrumentStatus,SourcePaymentId,BankAccountId,Notes)
VALUES(@no,@bank,@direction,@party,@amount,@issue,@due,'ISSUED',@payment,@account,@notes)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@no", input.ChequeNo.Trim());
                        cmd.Parameters.AddWithValue("@bank", bankCode);
                        cmd.Parameters.AddWithValue("@direction", chequeDirection);
                        cmd.Parameters.AddWithValue("@party", input.PartyId);
                        cmd.Parameters.AddWithValue("@amount", input.AmountRial);
                        cmd.Parameters.AddWithValue("@issue", paymentAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@due", input.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@payment", paymentId);
                        cmd.Parameters.AddWithValue("@account", input.BankAccountId.Value);
                        cmd.Parameters.AddWithValue("@notes", input.Description ?? "");
                        cmd.ExecuteNonQuery();
                    }
                    int chequeId = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                    AddChequeEvent(c, tx, chequeId, "ISSUED", documentId, input.ReferenceNo, input.Description);
                }

                foreach (var allocation in allocations)
                {
                    ValidateTarget(c, tx, input.PartyId, input.Direction, allocation.TargetDocumentId);
                    using (var cmd = new SQLiteCommand(@"
INSERT INTO InvoicePaymentAllocations(PaymentTransactionId,TargetDocumentId,AllocatedAmountRial)
VALUES(@payment,@target,@amount)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@payment", paymentId);
                        cmd.Parameters.AddWithValue("@target", allocation.TargetDocumentId);
                        cmd.Parameters.AddWithValue("@amount", allocation.AmountRial);
                        cmd.ExecuteNonQuery();
                    }
                }

                Audit(c, tx, "PAYMENT_CREATE", "PaymentTransaction", paymentId,
                    input.Direction + "|" + input.Method + "|" + allocated.ToString(CultureInfo.InvariantCulture));
                tx.Commit();
                return new PaymentCreationResult {
                    DocumentId = documentId,
                    PaymentTransactionId = paymentId,
                    DocumentNo = documentNo,
                    AmountRial = input.AmountRial,
                    AllocatedRial = allocated,
                    UnallocatedCreditRial = input.AmountRial - allocated,
                    Status = "REVIEW"
                };
            }
        }

        public static void AllocateExistingCredit(int paymentTransactionId, IList<PaymentAllocationLineInput> allocations)
        {
            if (paymentTransactionId <= 0) throw new ArgumentException("پرداخت معتبر نیست.");
            if (allocations == null || allocations.Count == 0) throw new ArgumentException("حداقل یک تخصیص وارد کنید.");
            if (allocations.Any(x => x == null || x.TargetDocumentId <= 0 || x.AmountRial <= 0))
                throw new ArgumentException("ردیف تخصیص باید سند مقصد و مبلغ مثبت داشته باشد.");
            if (allocations.GroupBy(x => x.TargetDocumentId).Any(g => g.Count() > 1))
                throw new ArgumentException("برای هر فاکتور فقط یک ردیف تخصیص مجاز است.");

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int partyId;
                string direction, status;
                long amount;
                using (var cmd = new SQLiteCommand(@"
SELECT p.PartyId,p.PaymentDirection,p.AmountRial,d.Status
FROM PaymentTransactions p JOIN Documents d ON d.Id=p.DocumentId
WHERE p.Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", paymentTransactionId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("پرداخت پیدا نشد.");
                        partyId = r.GetInt32(0);
                        direction = r.GetString(1);
                        amount = r.GetInt64(2);
                        status = r.GetString(3);
                    }
                }
                if (status != "APPROVED") throw new InvalidOperationException("فقط اعتبار پرداخت تأییدشده قابل تخصیص است.");
                long alreadyAllocated = GetEffectiveAllocated(c, tx, paymentTransactionId);
                long requested = allocations.Aggregate(0L, (sum, x) => checked(sum + x.AmountRial));
                if (requested > amount - alreadyAllocated)
                    throw new InvalidOperationException("مبلغ تخصیص از اعتبار آزاد این پرداخت بیشتر است.");

                foreach (var allocation in allocations)
                {
                    ValidateTarget(c, tx, partyId, direction, allocation.TargetDocumentId);
                    using (var cmd = new SQLiteCommand(@"
INSERT INTO InvoicePaymentAllocations(PaymentTransactionId,TargetDocumentId,AllocatedAmountRial)
VALUES(@payment,@target,@amount)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@payment", paymentTransactionId);
                        cmd.Parameters.AddWithValue("@target", allocation.TargetDocumentId);
                        cmd.Parameters.AddWithValue("@amount", allocation.AmountRial);
                        cmd.ExecuteNonQuery();
                    }
                }
                Audit(c, tx, "PAYMENT_CREDIT_ALLOCATE", "PaymentTransaction", paymentTransactionId,
                    requested.ToString(CultureInfo.InvariantCulture));
                tx.Commit();
            }
        }

        public static void ReverseAllocation(int allocationId, long amountRial, string reason)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER")
                throw new UnauthorizedAccessException("اصلاح تخصیص پرداخت فقط برای مدیر یا سرپرست مجاز است.");
            if (allocationId <= 0 || amountRial <= 0 || string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("شناسه، مبلغ اصلاح و علت الزامی است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                long allocated;
                long reversed;
                int paymentDocumentId;
                using (var cmd = new SQLiteCommand(@"
SELECT a.AllocatedAmountRial,p.DocumentId,
COALESCE((SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id),0)
FROM InvoicePaymentAllocations a
JOIN PaymentTransactions p ON p.Id=a.PaymentTransactionId
WHERE a.Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", allocationId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("تخصیص پیدا نشد.");
                        allocated = r.GetInt64(0);
                        paymentDocumentId = r.GetInt32(1);
                        reversed = r.GetInt64(2);
                    }
                }
                if (GetDocumentStatus(c, tx, paymentDocumentId) != "APPROVED" && GetDocumentStatus(c, tx, paymentDocumentId) != "POSTED")
                    throw new InvalidOperationException("تخصیص سند تأییدنشده از مسیر اصلاح رسمی قابل برگشت نیست.");
                if (amountRial > allocated - reversed)
                    throw new InvalidOperationException("مبلغ برگشت از تخصیص باقی‌مانده بیشتر است.");
                string now = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"
INSERT INTO PaymentAllocationReversals
(AllocationId,ReversedAmountRial,Reason,CreatedAt,CreatedBy,ApprovedAt,ApprovedBy)
VALUES(@allocation,@amount,@reason,@at,@user,@at,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@allocation", allocationId);
                    cmd.Parameters.AddWithValue("@amount", amountRial);
                    cmd.Parameters.AddWithValue("@reason", reason.Trim());
                    cmd.Parameters.AddWithValue("@at", now);
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }
                Audit(c, tx, "PAYMENT_ALLOCATION_REVERSE", "PaymentAllocation", allocationId,
                    amountRial.ToString(CultureInfo.InvariantCulture) + "|" + reason.Trim());
                tx.Commit();
            }
        }

        internal static void ValidatePaymentForApproval(SQLiteConnection c, SQLiteTransaction tx, int documentId)
        {
            int paymentId, partyId;
            string direction, method, documentType;
            long amount;
            using (var cmd = new SQLiteCommand(@"
SELECT p.Id,p.PartyId,p.PaymentDirection,p.Method,p.AmountRial,d.DocumentType
FROM PaymentTransactions p JOIN Documents d ON d.Id=p.DocumentId
WHERE p.DocumentId=@doc", c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    paymentId = r.GetInt32(0);
                    partyId = r.GetInt32(1);
                    direction = r.GetString(2);
                    method = r.GetString(3);
                    amount = r.GetInt64(4);
                    documentType = r.GetString(5);
                }
            }
            if (amount <= 0) throw new InvalidOperationException("مبلغ پرداخت/دریافت باید بیشتر از صفر باشد.");
            string expectedPrefix = direction == "PAYMENT" ? "PAYMENT_" : "RECEIPT_";
            if (!documentType.StartsWith(expectedPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("نوع سند با جهت پرداخت/دریافت سازگار نیست.");

            long allocated = GetEffectiveAllocated(c, tx, paymentId);
            if (allocated > amount) throw new InvalidOperationException("جمع تخصیص‌های پرداخت از مبلغ آن بیشتر است.");

            using (var cmd = new SQLiteCommand(@"
SELECT COUNT(*)
FROM InvoicePaymentAllocations a
JOIN Documents target ON target.Id=a.TargetDocumentId
WHERE a.PaymentTransactionId=@payment
AND (target.PartyId<>@party OR target.Status NOT IN ('APPROVED','POSTED')
 OR (@direction='PAYMENT' AND target.DocumentType<>'PURCHASE_INVOICE')
 OR (@direction='RECEIPT' AND target.DocumentType NOT IN ('SALE_INVOICE_CONSIGNMENT','SALE_INVOICE_OUTRIGHT')))", c, tx))
            {
                cmd.Parameters.AddWithValue("@payment", paymentId);
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                    throw new InvalidOperationException("تمام فاکتورهای مقصد باید تأییدشده و متعلق به همان طرف حساب باشند.");
            }

            if (method == "BANK_TRANSFER")
            {
                string expectedDirection = direction == "PAYMENT" ? "OUT" : "IN";
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM BankTransactions WHERE PaymentTransactionId=@p AND Direction=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@p", paymentId);
                    cmd.Parameters.AddWithValue("@d", expectedDirection);
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                        throw new InvalidOperationException("برای انتقال بانکی سند تراکنش بانکی معتبر ثبت نشده است.");
                }
            }
            else if (method == "CHEQUE")
            {
                string expectedDirection = direction == "PAYMENT" ? "PAYABLE" : "RECEIVABLE";
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM ChequeRegister WHERE SourcePaymentId=@p AND Direction=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@p", paymentId);
                    cmd.Parameters.AddWithValue("@d", expectedDirection);
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                        throw new InvalidOperationException("برای پرداخت چکی، ثبت چک متناظر الزامی است.");
                }
            }
        }

        private static IList<PaymentCreditRow> GetPayments(int partyId, string direction, bool approvedOnly)
        {
            var rows = new List<PaymentCreditRow>();
            string statusFilter = approvedOnly ? "AND d.Status IN ('APPROVED','POSTED')" : "";
            string sql = @"
SELECT p.Id,p.DocumentId,d.DocumentNo,d.DocumentDate,p.PaymentDirection,p.Method,d.Status,p.AmountRial,
COALESCE((
    SELECT SUM(a.AllocatedAmountRial - COALESCE((
        SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id
    ),0))
    FROM InvoicePaymentAllocations a WHERE a.PaymentTransactionId=p.Id
),0) AS Allocated
FROM PaymentTransactions p
JOIN Documents d ON d.Id=p.DocumentId
WHERE p.PartyId=@party AND p.PaymentDirection=@direction " + statusFilter + @"
ORDER BY d.DocumentDate DESC,d.Id DESC";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        long amount = r.GetInt64(7);
                        long allocated = r.IsDBNull(8) ? 0L : Convert.ToInt64(r.GetValue(8), CultureInfo.InvariantCulture);
                        rows.Add(new PaymentCreditRow {
                            PaymentTransactionId = r.GetInt32(0),
                            DocumentId = r.GetInt32(1),
                            DocumentNo = r.GetString(2),
                            DocumentDate = r.GetString(3),
                            Direction = r.GetString(4),
                            Method = r.GetString(5),
                            Status = r.GetString(6),
                            AmountRial = amount,
                            AllocatedRial = allocated,
                            AvailableRial = Math.Max(0L, amount - allocated)
                        });
                    }
            }
            return rows;
        }

        private static void ValidateInput(PaymentCreateInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            ValidateDirection(input.Direction);
            if (input.PartyId <= 0 || input.AmountRial <= 0) throw new ArgumentException("طرف حساب و مبلغ مثبت الزامی است.");
            if (Array.IndexOf(Methods, input.Method) < 0) throw new ArgumentException("روش پرداخت معتبر نیست.");
            if ((input.Method == "BANK_TRANSFER" || input.Method == "CHEQUE") && !input.BankAccountId.HasValue)
                throw new ArgumentException("برای انتقال بانکی یا چک، حساب بانکی را انتخاب کنید.");
            if (input.Method == "CHEQUE")
            {
                if (string.IsNullOrWhiteSpace(input.ChequeNo) || !input.DueDate.HasValue)
                    throw new ArgumentException("شماره چک و سررسید الزامی است.");
                DateTime paymentAt = input.PaymentAt == DateTime.MinValue ? DateTime.Now : input.PaymentAt;
                if (input.DueDate.Value.Date < paymentAt.Date) throw new ArgumentException("سررسید چک قبل از تاریخ ثبت است.");
            }
        }

        private static void ValidateDirection(string direction)
        {
            if (direction != "PAYMENT" && direction != "RECEIPT")
                throw new ArgumentException("جهت پرداخت/دریافت نامعتبر است.");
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

        private static string GetBankCode(SQLiteConnection c, SQLiteTransaction tx, int bankAccountId)
        {
            using (var cmd = new SQLiteCommand(@"
SELECT b.Code FROM BankAccounts a JOIN Banks b ON b.Id=a.BankId
WHERE a.Id=@id AND a.IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", bankAccountId);
                string code = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("حساب بانکی فعال پیدا نشد.");
                return code;
            }
        }

        private static void ValidateTarget(SQLiteConnection c, SQLiteTransaction tx, int partyId, string direction, int targetDocumentId)
        {
            using (var cmd = new SQLiteCommand("SELECT PartyId,DocumentType,Status FROM Documents WHERE Id=@id", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", targetDocumentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("فاکتور مقصد پیدا نشد.");
                    if (r.GetInt32(0) != partyId) throw new InvalidOperationException("طرف حساب فاکتور با پرداخت یکسان نیست.");
                    if (r.GetString(2) != "APPROVED" && r.GetString(2) != "POSTED") throw new InvalidOperationException("فقط فاکتور تأییدشده یا ثبت‌شده در دفتر کل قابل تخصیص است.");
                    string type = r.GetString(1);
                    if (direction == "PAYMENT" && type != "PURCHASE_INVOICE")
                        throw new InvalidOperationException("پرداخت فقط به فاکتور خرید قابل تخصیص است.");
                    if (direction == "RECEIPT" && type != "SALE_INVOICE_CONSIGNMENT" && type != "SALE_INVOICE_OUTRIGHT")
                        throw new InvalidOperationException("دریافت فقط به فاکتور فروش قابل تخصیص است.");
                }
            }
        }

        private static long GetEffectiveAllocated(SQLiteConnection c, SQLiteTransaction tx, int paymentId)
        {
            using (var cmd = new SQLiteCommand(@"
SELECT COALESCE(SUM(a.AllocatedAmountRial - COALESCE((
    SELECT SUM(r.ReversedAmountRial) FROM PaymentAllocationReversals r WHERE r.AllocationId=a.Id
),0)),0)
FROM InvoicePaymentAllocations a WHERE a.PaymentTransactionId=@p", c, tx))
            {
                cmd.Parameters.AddWithValue("@p", paymentId);
                return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static string GetDocumentStatus(SQLiteConnection c, SQLiteTransaction tx, int documentId)
        {
            using (var cmd = new SQLiteCommand("SELECT Status FROM Documents WHERE Id=@id", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                return Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static int InsertDocument(SQLiteConnection c, SQLiteTransaction tx, string no, string type,
            DateTime date, int? partyId, long amountRial, string notes)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'REVIEW',@party,@amount,@notes,@user,@at,@key)", c, tx))
            {
                cmd.Parameters.AddWithValue("@no", no);
                cmd.Parameters.AddWithValue("@type", type);
                cmd.Parameters.AddWithValue("@date", date.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party", partyId.HasValue ? (object)partyId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@amount", amountRial);
                cmd.Parameters.AddWithValue("@notes", notes ?? "");
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static string NextDocumentNo(SQLiteConnection c, SQLiteTransaction tx, string type, int year)
        {
            string key = "DOC:" + type + ":" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            {
                cmd.Parameters.AddWithValue("@k", key);
                return type + "-" + year.ToString(CultureInfo.InvariantCulture) + "-" +
                    Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture).ToString("D6", CultureInfo.InvariantCulture);
            }
        }

        private static void AddChequeEvent(SQLiteConnection c, SQLiteTransaction tx, int chequeId, string eventType,
            int documentId, string referenceNo, string notes)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO ChequeEvents(ChequeId,EventType,EventAt,ReferenceNo,Notes,CreatedBy,EventDocumentId,PostingStatus)
VALUES(@cheque,@type,@at,@reference,@notes,@user,@doc,'PENDING')", c, tx))
            {
                cmd.Parameters.AddWithValue("@cheque", chequeId);
                cmd.Parameters.AddWithValue("@type", eventType);
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@reference", referenceNo ?? "");
                cmd.Parameters.AddWithValue("@notes", notes ?? "");
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@doc", documentId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void Audit(SQLiteConnection c, SQLiteTransaction tx, string action, string entityType, int entityId, string details)
        {
            using (var cmd = new SQLiteCommand(@"
INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@user,@action,@entity,@id,@at,@details)", c, tx))
            {
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@action", action);
                cmd.Parameters.AddWithValue("@entity", entityType);
                cmd.Parameters.AddWithValue("@id", entityId.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@details", details ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}
