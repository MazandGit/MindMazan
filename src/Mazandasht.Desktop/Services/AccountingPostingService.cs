using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class JournalLineRow
    {
        public string EntryNo { get; set; }
        public string EntryDate { get; set; }
        public string DocumentNo { get; set; }
        public string AccountCode { get; set; }
        public string AccountTitle { get; set; }
        public string PartyName { get; set; }
        public string CostCenterCode { get; set; }
        public long DebitRial { get; set; }
        public long CreditRial { get; set; }
        public string Memo { get; set; }
    }

    public sealed class PostingResult
    {
        public long JournalEntryId { get; set; }
        public string EntryNo { get; set; }
        public long DebitRial { get; set; }
        public long CreditRial { get; set; }
    }

    public static class AccountingPostingService
    {
        private sealed class RuleLine
        {
            public int? AccountId;
            public string AccountSource;
            public string Side;
            public string AmountSource;
            public decimal Multiplier;
            public bool RequiresParty;
            public string CostCenter;
            public string Memo;
        }

        private sealed class ExpenseLineValue
        {
            public long AmountRial;
            public string CostCenterCode;
            public string Description;
            public string LedgerAccountCode;
        }

        private sealed class PostingLineValue
        {
            public int AccountId;
            public string Side;
            public long AmountRial;
            public bool RequiresParty;
            public string CostCenterCode;
            public string Memo;
        }

        public static PostingResult PostApprovedDocument(int documentId)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER")
                throw new UnauthorizedAccessException("ثبت قطعی دفتر کل فقط برای مدیر یا سرپرست مجاز است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string docNo, type, date, status, notes;
                int? partyId;
                long amount;
                using (var cmd = new SQLiteCommand(@"SELECT DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,COALESCE(Notes,'')
FROM Documents WHERE Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("سند پیدا نشد.");
                        docNo = r.GetString(0); type = r.GetString(1); date = r.GetString(2); status = r.GetString(3);
                        partyId = r.IsDBNull(4) ? (int?)null : r.GetInt32(4);
                        amount = r.GetInt64(5); notes = r.GetString(6);
                    }
                }
                if (status != "APPROVED") throw new InvalidOperationException("فقط سند تأییدشده قابل Posting است.");
                using (var cmd = new SQLiteCommand("SELECT Id,Status FROM JournalEntries WHERE DocumentId=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d", documentId);
                    using (var r = cmd.ExecuteReader())
                        if (r.Read())
                        {
                            if (r.GetString(1) == "POSTED") throw new InvalidOperationException("این سند قبلاً به دفتر کل ثبت شده است.");
                            throw new InvalidOperationException("برای سند یک پیش‌نویس دفتر روزنامه وجود دارد؛ ابتدا آن را بررسی کنید.");
                        }
                }

                string ruleType = ResolveRuleType(c, tx, documentId, type);
                var ruleLines = LoadActiveRule(c, tx, ruleType);
                if (ruleLines.Count < 2)
                    throw new InvalidOperationException("برای نوع سند " + ruleType + " قاعده Posting فعال و تأییدشده تعریف نشده است.");

                long debit = 0, credit = 0;
                var values = new List<PostingLineValue>();
                foreach (var line in ruleLines)
                {
                    if (line.AmountSource == "EXPENSE_LINES")
                    {
                        var expenseLines = LoadExpenseLines(c, tx, documentId);
                        if (expenseLines.Count == 0) throw new InvalidOperationException("برای سند هزینه ردیف هزینه ثبت نشده است.");
                        foreach (var expenseLine in expenseLines)
                        {
                            long value = Multiply(expenseLine.AmountRial, line.Multiplier);
                            if (value == 0) continue;
                            int accountId = line.AccountSource == "EXPENSE_CATEGORY"
                                ? ResolveExpenseCategoryAccount(c, tx, expenseLine.LedgerAccountCode)
                                : line.AccountId.Value;
                            if (line.RequiresParty && !partyId.HasValue)
                                throw new InvalidOperationException("قاعده Posting به طرف حساب نیاز دارد ولی سند فاقد طرف حساب است.");
                            string costCenter = string.IsNullOrWhiteSpace(expenseLine.CostCenterCode) ? line.CostCenter : expenseLine.CostCenterCode;
                            if (string.IsNullOrWhiteSpace(costCenter))
                                throw new InvalidOperationException("برای هر ردیف هزینه باید مرکز هزینه تعیین شده باشد؛ Posting متوقف شد.");
                            CostCenterService.EnsureActiveCostCenter(c, tx, costCenter);
                            values.Add(new PostingLineValue {
                                AccountId = accountId, Side = line.Side, AmountRial = value,
                                RequiresParty = line.RequiresParty, CostCenterCode = costCenter,
                                Memo = string.IsNullOrWhiteSpace(line.Memo) ? expenseLine.Description : line.Memo
                            });
                            if (line.Side == "DEBIT") debit = checked(debit + value); else credit = checked(credit + value);
                        }
                    }
                    else
                    {
                        if (line.AccountSource != "FIXED" || !line.AccountId.HasValue)
                            throw new InvalidOperationException("منبع حساب پویا فقط برای EXPENSE_LINES پشتیبانی می‌شود.");
                        long baseAmount = ResolveAmount(c, tx, documentId, type, amount, line.AmountSource);
                        long value = Multiply(baseAmount, line.Multiplier);
                        if (value < 0) throw new InvalidOperationException("مبلغ خط Posting منفی است.");
                        if (value == 0) continue;
                        if (line.RequiresParty && !partyId.HasValue)
                            throw new InvalidOperationException("قاعده Posting به طرف حساب نیاز دارد ولی سند فاقد طرف حساب است.");
                        values.Add(new PostingLineValue {
                            AccountId = line.AccountId.Value, Side = line.Side, AmountRial = value,
                            RequiresParty = line.RequiresParty, CostCenterCode = line.CostCenter, Memo = line.Memo
                        });
                        if (line.Side == "DEBIT") debit = checked(debit + value); else credit = checked(credit + value);
                    }
                }

                if (debit <= 0 || debit != credit)
                    throw new InvalidOperationException("سند متوازن نیست؛ بدهکار " + debit + " و بستانکار " + credit + " ریال.");

                string entryNo = NextEntryNo(c, tx, date);
                using (var cmd = new SQLiteCommand(@"INSERT INTO JournalEntries
(EntryNo,EntryDate,DocumentId,SourceDocumentType,Status,IdempotencyKey,Description,CreatedAt,CreatedBy)
VALUES(@no,@date,@doc,@type,'DRAFT',@key,@desc,@at,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@no", entryNo);
                    cmd.Parameters.AddWithValue("@date", date);
                    cmd.Parameters.AddWithValue("@doc", documentId);
                    cmd.Parameters.AddWithValue("@type", type);
                    cmd.Parameters.AddWithValue("@key", "POST:" + documentId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@desc", notes);
                    cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }
                long journalId = Convert.ToInt64(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                int lineNo = 0;
                foreach (var value in values)
                {
                    lineNo++;
                    using (var cmd = new SQLiteCommand(@"INSERT INTO JournalLines
(JournalEntryId,LineNo,AccountId,PartyId,DebitRial,CreditRial,CostCenterCode,Memo)
VALUES(@entry,@line,@account,@party,@debit,@credit,@cost,@memo)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@entry", journalId);
                        cmd.Parameters.AddWithValue("@line", lineNo);
                        cmd.Parameters.AddWithValue("@account", value.AccountId);
                        cmd.Parameters.AddWithValue("@party", value.RequiresParty && partyId.HasValue ? (object)partyId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@debit", value.Side == "DEBIT" ? value.AmountRial : 0L);
                        cmd.Parameters.AddWithValue("@credit", value.Side == "CREDIT" ? value.AmountRial : 0L);
                        cmd.Parameters.AddWithValue("@cost", string.IsNullOrWhiteSpace(value.CostCenterCode) ? (object)DBNull.Value : value.CostCenterCode);
                        cmd.Parameters.AddWithValue("@memo", string.IsNullOrWhiteSpace(value.Memo) ? docNo : value.Memo);
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = new SQLiteCommand(@"UPDATE JournalEntries SET Status='POSTED',PostedAt=@at,PostedBy=@user WHERE Id=@id AND Status='DRAFT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", journalId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("تغییر وضعیت دفتر روزنامه ناموفق بود.");
                }
                using (var cmd = new SQLiteCommand("UPDATE Documents SET Status='POSTED' WHERE Id=@id AND Status='APPROVED'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("وضعیت سند در حین Posting تغییر کرده است.");
                }
                if (type == "CHEQUE_EVENT")
                {
                    using (var cmd = new SQLiteCommand("UPDATE ChequeEvents SET PostingStatus='POSTED' WHERE EventDocumentId=@doc", c, tx))
                    { cmd.Parameters.AddWithValue("@doc", documentId); cmd.ExecuteNonQuery(); }
                }
                Audit(c, tx, "POST", "JournalEntry", journalId, "document=" + docNo + ";debit=" + debit + ";credit=" + credit);
                tx.Commit();
                return new PostingResult { JournalEntryId=journalId, EntryNo=entryNo, DebitRial=debit, CreditRial=credit };
            }
        }

        public static IList<JournalLineRow> GetGeneralLedger(DateTime from, DateTime to, string accountCode, string costCenterCode = null)
        {
            if (to.Date < from.Date) throw new ArgumentException("بازه تاریخ نامعتبر است.");
            var rows = new List<JournalLineRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT EntryNo,EntryDate,DocumentNo,AccountCode,AccountTitle,PartyName,CostCenterCode,DebitRial,CreditRial,Memo
FROM vw_GeneralLedger WHERE date(EntryDate)>=date(@from) AND date(EntryDate)<=date(@to)
AND (@account='' OR AccountCode=@account) AND (@cost='' OR CostCenterCode=@cost)
ORDER BY EntryDate DESC,JournalEntryId DESC,AccountCode", c))
            {
                cmd.Parameters.AddWithValue("@from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@to", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@account", accountCode ?? "");
                cmd.Parameters.AddWithValue("@cost", costCenterCode ?? "");
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new JournalLineRow {
                        EntryNo = r.GetString(0), EntryDate = DateFormattingService.ToPersianDateTime(r.GetString(1)),
                        DocumentNo = r.GetString(2), AccountCode = r.GetString(3), AccountTitle = r.GetString(4),
                        PartyName = r.GetString(5), CostCenterCode = r.IsDBNull(6) ? "" : r.GetString(6),
                        DebitRial = r.GetInt64(7), CreditRial = r.GetInt64(8), Memo = r.IsDBNull(9) ? "" : r.GetString(9)
                    });
            }
            return rows;
        }

        public static IList<PendingDocumentRow> GetApprovedUnposted()
        {
            var rows = new List<PendingDocumentRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT d.Id,d.DocumentNo,d.DocumentType,d.DocumentDate,COALESCE(p.Name,''),d.AmountRial,d.Status
FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId
LEFT JOIN JournalEntries j ON j.DocumentId=d.Id
WHERE d.Status='APPROVED' AND j.Id IS NULL ORDER BY d.DocumentDate,d.Id", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new PendingDocumentRow {
                    Id=r.GetInt32(0), DocumentNo=r.GetString(1), DocumentType=r.GetString(2),
                    DocumentDate=DateFormattingService.ToPersianDateTime(r.GetString(3)), PartyName=r.GetString(4),
                    AmountRial=r.GetInt64(5), Status=r.GetString(6)
                });
            return rows;
        }

        private static string ResolveRuleType(SQLiteConnection c, SQLiteTransaction tx, int documentId, string documentType)
        {
            if (documentType != "CHEQUE_EVENT") return documentType;
            using (var cmd = new SQLiteCommand("SELECT EventType FROM ChequeEvents WHERE EventDocumentId=@doc ORDER BY Id DESC LIMIT 1", c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                string eventType = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(eventType)) throw new InvalidOperationException("نوع رویداد چک برای سند مرجع پیدا نشد.");
                return "CHEQUE_" + eventType.Trim().ToUpperInvariant();
            }
        }

        private static List<RuleLine> LoadActiveRule(SQLiteConnection c, SQLiteTransaction tx, string type)
        {
            var result = new List<RuleLine>();
            using (var cmd = new SQLiteCommand(@"SELECT l.AccountId,l.AccountSource,l.Side,l.AmountSource,l.Multiplier,l.RequiresParty,l.CostCenterCode,l.MemoTemplate,
COALESCE(a.IsActive,0),COALESCE(a.IsPostable,0)
FROM PostingRules r JOIN PostingRuleLines l ON l.PostingRuleId=r.Id
LEFT JOIN ChartOfAccounts a ON a.Id=l.AccountId
WHERE r.SourceDocumentType=@type AND r.IsActive=1 AND r.ApprovedBy IS NOT NULL ORDER BY r.Version DESC,l.LineNo", c, tx))
            {
                cmd.Parameters.AddWithValue("@type", type);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        int? account = r.IsDBNull(0) ? (int?)null : r.GetInt32(0);
                        string accountSource = r.GetString(1);
                        string side = r.GetString(2);
                        string source = r.GetString(3);
                        decimal multiplier = decimal.Parse(r.GetString(4), CultureInfo.InvariantCulture);
                        if (side != "DEBIT" && side != "CREDIT") throw new InvalidOperationException("سمت حساب Posting Rule نامعتبر است.");
                        if (accountSource == "FIXED" && (!account.HasValue || r.GetInt32(8) != 1 || r.GetInt32(9) != 1))
                            throw new InvalidOperationException("حساب ثابت قاعده Posting غیرفعال یا غیرقابل ثبت است.");
                        if (accountSource == "EXPENSE_CATEGORY" && source != "EXPENSE_LINES")
                            throw new InvalidOperationException("منبع حساب دسته هزینه فقط برای ردیف‌های هزینه مجاز است.");
                        result.Add(new RuleLine {
                            AccountId=account, AccountSource=accountSource, Side=side, AmountSource=source,
                            Multiplier=multiplier, RequiresParty=r.GetInt32(5)==1,
                            CostCenter=r.IsDBNull(6)?null:r.GetString(6), Memo=r.IsDBNull(7)?null:r.GetString(7)
                        });
                    }
            }
            return result;
        }

        private static List<ExpenseLineValue> LoadExpenseLines(SQLiteConnection c, SQLiteTransaction tx, int documentId)
        {
            var rows = new List<ExpenseLineValue>();
            using (var cmd = new SQLiteCommand(@"SELECT l.AmountRial,COALESCE(l.CostCenterCode,''),COALESCE(l.Description,''),COALESCE(cat.LedgerAccountCode,'')
FROM ExpenseLines l
JOIN ExpenseDocuments e ON e.DocumentId=l.ExpenseDocumentId
JOIN ExpenseCategories cat ON cat.Id=l.ExpenseCategoryId
WHERE e.DocumentId=@doc ORDER BY l.LineNo", c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new ExpenseLineValue {
                        AmountRial=r.GetInt64(0), CostCenterCode=r.GetString(1),
                        Description=r.GetString(2), LedgerAccountCode=r.GetString(3)
                    });
            }
            return rows;
        }

        private static int ResolveExpenseCategoryAccount(SQLiteConnection c, SQLiteTransaction tx, string accountCode)
        {
            if (string.IsNullOrWhiteSpace(accountCode)) throw new InvalidOperationException("برای یک دسته هزینه حساب دفتر کل تعیین نشده است.");
            using (var cmd = new SQLiteCommand("SELECT Id FROM ChartOfAccounts WHERE AccountCode=@code AND IsActive=1 AND IsPostable=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@code", accountCode);
                object value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value) throw new InvalidOperationException("حساب متصل به دسته هزینه فعال یا قابل ثبت نیست: " + accountCode);
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
        }

        private static long ResolveAmount(SQLiteConnection c, SQLiteTransaction tx, int documentId, string type, long documentAmount, string source)
        {
            if (source == "DOCUMENT_AMOUNT" || source == "SALE_RECEIVABLE_AMOUNT") return documentAmount;
            if (source == "PURCHASE_SUBTOTAL") return QueryDocumentAmount(c, tx, "SELECT SubtotalRial FROM PurchaseInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور خرید پیدا نشد.");
            if (source == "PURCHASE_DISCOUNT") return QueryDocumentAmount(c, tx, "SELECT DiscountRial FROM PurchaseInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور خرید پیدا نشد.");
            if (source == "PURCHASE_VAT") return QueryDocumentAmount(c, tx, "SELECT VatRial FROM PurchaseInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور خرید پیدا نشد.");
            if (source == "PURCHASE_OTHER_ADJUSTMENTS") return QueryDocumentAmount(c, tx, "SELECT OtherAdjustmentsRial FROM PurchaseInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور خرید پیدا نشد.");
            if (source == "PURCHASE_FINAL_AMOUNT") return QueryDocumentAmount(c, tx, "SELECT FinalAmountRial FROM PurchaseInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور خرید پیدا نشد.");
            if (source == "SALE_DECLARED_GROSS") return QueryDocumentAmount(c, tx, "SELECT DeclaredAmountRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_SYSTEM_GROSS") return QueryDocumentAmount(c, tx, "SELECT SystemCalculatedGrossRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_COMMISSION") return QueryDocumentAmount(c, tx, "SELECT CommissionRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_DECLARED_NET") return QueryDocumentAmount(c, tx, "SELECT DeclaredNetRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_SYSTEM_NET") return QueryDocumentAmount(c, tx, "SELECT SystemCalculatedNetRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_VAT") return QueryDocumentAmount(c, tx, "SELECT VatRial FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_NET_REVENUE_BASE")
                return QueryDocumentAmount(c, tx, "SELECT CASE WHEN VatTreatment='INCLUDED' THEN DeclaredNetRial-VatRial ELSE DeclaredNetRial END FROM SaleInvoices WHERE DocumentId=@d", documentId, "اطلاعات فاکتور فروش پیدا نشد.");
            if (source == "SALE_DEDUCTED_CHARGES")
            {
                using (var cmd = new SQLiteCommand(@"SELECT COALESCE(SUM(AmountRial),0) FROM SaleInvoiceCharges
WHERE SaleInvoiceId=(SELECT Id FROM SaleInvoices WHERE DocumentId=@d) AND Treatment='DEDUCT_FROM_PROCEEDS'", c, tx))
                { cmd.Parameters.AddWithValue("@d", documentId); return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
            }
            if (source == "EXPENSE_AMOUNT" || source == "WORKFORCE_OVERHEAD_AMOUNT")
                return QueryDocumentAmount(c, tx, "SELECT AmountRial FROM ExpenseDocuments WHERE DocumentId=@d", documentId, "سند هزینه پیدا نشد.");
            if (source == "PAYMENT_AMOUNT")
                return QueryDocumentAmount(c, tx, "SELECT AmountRial FROM PaymentTransactions WHERE DocumentId=@d", documentId, "سند پرداخت/دریافت پیدا نشد.");
            if (source == "CHEQUE_AMOUNT")
            {
                using (var cmd = new SQLiteCommand(@"
SELECT COALESCE(
 (SELECT q.AmountRial FROM ChequeEvents e JOIN ChequeRegister q ON q.Id=e.ChequeId WHERE e.EventDocumentId=@d ORDER BY e.Id DESC LIMIT 1),
 (SELECT q.AmountRial FROM ChequeRegister q JOIN PaymentTransactions p ON p.Id=q.SourcePaymentId WHERE p.DocumentId=@d ORDER BY q.Id DESC LIMIT 1),
 0)", c, tx))
                { cmd.Parameters.AddWithValue("@d", documentId); return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
            }
            if (source == "EXPENSE_LINES") throw new InvalidOperationException("EXPENSE_LINES باید به‌صورت ردیف‌های جداگانه گسترش یابد.");
            throw new InvalidOperationException("منبع مبلغ Posting Rule پشتیبانی نمی‌شود: " + source + " برای " + type);
        }

        private static long QueryDocumentAmount(SQLiteConnection c, SQLiteTransaction tx, string sql, int documentId, string error)
        {
            using (var cmd = new SQLiteCommand(sql, c, tx))
            {
                cmd.Parameters.AddWithValue("@d", documentId);
                object value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value) throw new InvalidOperationException(error);
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
        }

        private static long Multiply(long amount, decimal multiplier)
        {
            return checked((long)decimal.Round(amount * multiplier, 0, MidpointRounding.AwayFromZero));
        }

        private static string NextEntryNo(SQLiteConnection c, SQLiteTransaction tx, string date)
        {
            DateTime d = DateTime.Parse(date, CultureInfo.InvariantCulture);
            int year = new PersianCalendar().GetYear(d);
            string key = "JOURNAL:" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            {
                cmd.Parameters.AddWithValue("@k", key);
                return "JV-" + year.ToString(CultureInfo.InvariantCulture) + "-" +
                    Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture).ToString("D6", CultureInfo.InvariantCulture);
            }
        }

        private static void Audit(SQLiteConnection c, SQLiteTransaction tx, string action, string entity, long id, string detail)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,@e,@id,@at,@detail)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId);
                cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@e", entity);
                cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@detail", detail ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}