using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class AccountOption
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public override string ToString() { return Code + " — " + Title; }
    }

    public sealed class PostingRuleLineInput
    {
        public int LineNo { get; set; }
        public int? AccountId { get; set; }
        public string AccountSource { get; set; }
        public string Side { get; set; }
        public string AmountSource { get; set; }
        public decimal Multiplier { get; set; }
        public bool RequiresParty { get; set; }
        public string CostCenterCode { get; set; }
        public string MemoTemplate { get; set; }
    }

    public static class PostingRuleAdminService
    {
        private static readonly string[] DocumentTypes = {
            "PURCHASE_INVOICE","SALE_INVOICE_CONSIGNMENT","SALE_INVOICE_OUTRIGHT",
            "EXPENSE_UNPAID","EXPENSE_CASH","EXPENSE_BANK_TRANSFER",
            "PAYMENT_CASH","PAYMENT_BANK_TRANSFER","PAYMENT_CHEQUE","PAYMENT_OTHER",
            "RECEIPT_CASH","RECEIPT_BANK_TRANSFER","RECEIPT_CHEQUE","RECEIPT_OTHER",
            "CHEQUE","CHEQUE_ISSUED","CHEQUE_DELIVERED","CHEQUE_DEPOSITED",
            "CHEQUE_CLEARED","CHEQUE_BOUNCED","CHEQUE_CANCELLED","CHEQUE_CORRECTED",
            "WORKFORCE_OVERHEAD"
        };

        private static readonly string[] AmountSources = {
            "DOCUMENT_AMOUNT","PURCHASE_SUBTOTAL","PURCHASE_DISCOUNT","PURCHASE_VAT",
            "PURCHASE_OTHER_ADJUSTMENTS","PURCHASE_FINAL_AMOUNT",
            "SALE_DECLARED_GROSS","SALE_SYSTEM_GROSS","SALE_COMMISSION","SALE_DECLARED_NET",
            "SALE_SYSTEM_NET","SALE_VAT","SALE_NET_REVENUE_BASE","SALE_RECEIVABLE_AMOUNT","SALE_DEDUCTED_CHARGES",
            "EXPENSE_AMOUNT","EXPENSE_LINES","PAYMENT_AMOUNT","CHEQUE_AMOUNT","WORKFORCE_OVERHEAD_AMOUNT"
        };

        public static IList<AccountOption> GetPostableAccounts()
        {
            var rows = new List<AccountOption>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,AccountCode,Title FROM ChartOfAccounts WHERE IsActive=1 AND IsPostable=1 ORDER BY AccountCode", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new AccountOption { Id=r.GetInt32(0), Code=r.GetString(1), Title=r.GetString(2) });
            return rows;
        }

        public static IList<string> GetSupportedDocumentTypes() { return DocumentTypes.ToList(); }
        public static IList<string> GetSupportedAmountSources() { return AmountSources.ToList(); }

        public static int CreateAccount(string code, string title, string type, string normalSide)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("تعریف کدینگ فقط برای مدیر اصلی مجاز است.");
            string[] types = { "ASSET","LIABILITY","EQUITY","REVENUE","EXPENSE","CONTRA_ASSET","CONTRA_REVENUE" };
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title) || Array.IndexOf(types, type) < 0 ||
                (normalSide != "DEBIT" && normalSide != "CREDIT"))
                throw new ArgumentException("مشخصات حساب معتبر نیست.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT INTO ChartOfAccounts(AccountCode,Title,AccountType,NormalSide,IsPostable,IsActive,IsSystemDefault)
VALUES(@code,@title,@type,@side,1,1,0)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", code.Trim());
                    cmd.Parameters.AddWithValue("@title", title.Trim());
                    cmd.Parameters.AddWithValue("@type", type);
                    cmd.Parameters.AddWithValue("@side", normalSide);
                    cmd.ExecuteNonQuery();
                }
                int id = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                Audit(c, tx, "ACCOUNT_CREATE", "ChartOfAccount", id, code.Trim());
                tx.Commit();
                return id;
            }
        }

        public static int CreateRuleDraft(string sourceType, string title, IList<PostingRuleLineInput> lines, string notes)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("تعریف قاعده Posting فقط برای مدیر اصلی مجاز است.");
            sourceType = (sourceType ?? "").Trim().ToUpperInvariant();
            if (Array.IndexOf(DocumentTypes, sourceType) < 0) throw new ArgumentException("نوع سند Posting پشتیبانی نمی‌شود.");
            if (string.IsNullOrWhiteSpace(title) || lines == null || lines.Count < 2)
                throw new ArgumentException("عنوان قاعده و حداقل دو خط حسابداری الزامی است.");

            bool hasDebit = false, hasCredit = false;
            var normalized = new List<PostingRuleLineInput>();
            foreach (var line in lines)
            {
                if (line == null) throw new ArgumentException("خط خالی در قاعده وجود دارد.");
                string accountSource = string.IsNullOrWhiteSpace(line.AccountSource) ? "FIXED" : line.AccountSource.Trim().ToUpperInvariant();
                string side = (line.Side ?? "").Trim().ToUpperInvariant();
                string amountSource = (line.AmountSource ?? "").Trim().ToUpperInvariant();
                if (side != "DEBIT" && side != "CREDIT") throw new ArgumentException("سمت خط باید بدهکار یا بستانکار باشد.");
                if (Array.IndexOf(AmountSources, amountSource) < 0) throw new ArgumentException("منبع مبلغ پشتیبانی نمی‌شود: " + amountSource);
                if (line.Multiplier <= 0m || line.Multiplier > 1000000m) throw new ArgumentException("ضریب خط باید مثبت و محدود باشد.");
                if (accountSource != "FIXED" && accountSource != "EXPENSE_CATEGORY")
                    throw new ArgumentException("منبع حساب خط نامعتبر است.");
                if (accountSource == "EXPENSE_CATEGORY")
                {
                    if (amountSource != "EXPENSE_LINES" || line.AccountId.HasValue)
                        throw new ArgumentException("حساب پویا فقط برای EXPENSE_LINES مجاز است و نباید حساب ثابت داشته باشد.");
                }
                else
                {
                    if (!line.AccountId.HasValue || line.AccountId.Value <= 0)
                        throw new ArgumentException("برای خط با حساب ثابت، حساب قابل ثبت انتخاب کنید.");
                    ValidatePostableAccount(line.AccountId.Value);
                }
                if (!string.IsNullOrWhiteSpace(line.CostCenterCode)) CostCenterService.ValidateActiveCode(line.CostCenterCode);
                hasDebit |= side == "DEBIT";
                hasCredit |= side == "CREDIT";
                normalized.Add(new PostingRuleLineInput {
                    LineNo = normalized.Count + 1, AccountId = line.AccountId, AccountSource = accountSource,
                    Side = side, AmountSource = amountSource, Multiplier = line.Multiplier,
                    RequiresParty = line.RequiresParty, CostCenterCode = string.IsNullOrWhiteSpace(line.CostCenterCode) ? null : line.CostCenterCode.Trim(),
                    MemoTemplate = line.MemoTemplate
                });
            }
            if (!hasDebit || !hasCredit) throw new ArgumentException("قاعده باید دست‌کم یک خط بدهکار و یک خط بستانکار داشته باشد.");

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string ruleCode = "POST:" + sourceType;
                int version;
                using (var cmd = new SQLiteCommand("SELECT COALESCE(MAX(Version),0)+1 FROM PostingRules WHERE RuleCode=@code", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", ruleCode);
                    version = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                using (var cmd = new SQLiteCommand(@"INSERT INTO PostingRules
(RuleCode,Version,SourceDocumentType,Title,IsActive,CreatedAt,CreatedBy,ApprovedAt,ApprovedBy,Notes)
VALUES(@code,@version,@type,@title,0,@at,@user,NULL,NULL,@notes)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", ruleCode);
                    cmd.Parameters.AddWithValue("@version", version);
                    cmd.Parameters.AddWithValue("@type", sourceType);
                    cmd.Parameters.AddWithValue("@title", title.Trim());
                    cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@notes", notes ?? "");
                    cmd.ExecuteNonQuery();
                }
                int ruleId = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                foreach (var line in normalized) InsertLine(c, tx, ruleId, line);
                Audit(c, tx, "POSTING_RULE_DRAFT_CREATE", "PostingRule", ruleId, sourceType + "|v" + version);
                tx.Commit();
                return ruleId;
            }
        }

        public static void ApproveAndActivateRule(int ruleId)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER")
                throw new UnauthorizedAccessException("تأیید قاعده Posting فقط برای مدیر یا سرپرست مجاز است.");
            if (ruleId <= 0) throw new ArgumentException("شناسه قاعده معتبر نیست.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                string sourceType;
                using (var cmd = new SQLiteCommand("SELECT SourceDocumentType FROM PostingRules WHERE Id=@id AND IsActive=0 AND ApprovedBy IS NULL", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", ruleId);
                    sourceType = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                if (string.IsNullOrWhiteSpace(sourceType)) throw new InvalidOperationException("پیش‌نویس قاعده پیدا نشد یا قبلاً تأیید شده است.");

                int lineCount, debitCount, creditCount, invalidFixed;
                using (var cmd = new SQLiteCommand(@"
SELECT COUNT(*),SUM(CASE WHEN Side='DEBIT' THEN 1 ELSE 0 END),SUM(CASE WHEN Side='CREDIT' THEN 1 ELSE 0 END),
SUM(CASE WHEN AccountSource='FIXED' AND NOT EXISTS(
 SELECT 1 FROM ChartOfAccounts a WHERE a.Id=PostingRuleLines.AccountId AND a.IsActive=1 AND a.IsPostable=1
) THEN 1 ELSE 0 END)
FROM PostingRuleLines WHERE PostingRuleId=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", ruleId);
                    using (var r = cmd.ExecuteReader())
                    {
                        r.Read();
                        lineCount = r.GetInt32(0);
                        debitCount = r.IsDBNull(1) ? 0 : r.GetInt32(1);
                        creditCount = r.IsDBNull(2) ? 0 : r.GetInt32(2);
                        invalidFixed = r.IsDBNull(3) ? 0 : r.GetInt32(3);
                    }
                }
                if (lineCount < 2 || debitCount < 1 || creditCount < 1 || invalidFixed > 0)
                    throw new InvalidOperationException("ساختار قاعده ناقص است؛ حداقل دو خط، بدهکار و بستانکار و حساب‌های ثابت معتبر لازم است.");

                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM PostingRuleLines WHERE PostingRuleId=@id AND AccountSource='EXPENSE_CATEGORY' AND AmountSource='EXPENSE_LINES'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", ruleId);
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                    {
                        using (var check = new SQLiteCommand(@"
SELECT COUNT(*) FROM ExpenseCategories ec
LEFT JOIN ChartOfAccounts a ON a.AccountCode=ec.LedgerAccountCode AND a.IsActive=1 AND a.IsPostable=1
WHERE ec.IsActive=1 AND (ec.LedgerAccountCode IS NULL OR a.Id IS NULL)", c, tx))
                            if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
                                throw new InvalidOperationException("همه دسته‌های هزینه فعال باید به حساب فعال و قابل ثبت در دفتر کل متصل شوند.");
                    }
                }

                using (var cmd = new SQLiteCommand("UPDATE PostingRules SET IsActive=0 WHERE SourceDocumentType=@type", c, tx))
                { cmd.Parameters.AddWithValue("@type", sourceType); cmd.ExecuteNonQuery(); }
                using (var cmd = new SQLiteCommand("UPDATE PostingRules SET IsActive=1,ApprovedAt=@at,ApprovedBy=@user WHERE Id=@id AND IsActive=0", c, tx))
                {
                    cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", ruleId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("فعال‌سازی قاعده انجام نشد.");
                }
                Audit(c, tx, "POSTING_RULE_APPROVE_ACTIVATE", "PostingRule", ruleId, sourceType);
                tx.Commit();
            }
        }

        public static void CreateSimpleApprovedRule(string sourceType, string title, int debitAccountId, int creditAccountId, string amountSource)
        {
            if (debitAccountId <= 0 || creditAccountId <= 0 || debitAccountId == creditAccountId)
                throw new ArgumentException("حساب‌های بدهکار و بستانکار باید متفاوت و معتبر باشند.");
            var lines = new List<PostingRuleLineInput> {
                new PostingRuleLineInput { AccountId=debitAccountId, AccountSource="FIXED", Side="DEBIT", AmountSource=amountSource, Multiplier=1m, RequiresParty=true, MemoTemplate="Debit source document" },
                new PostingRuleLineInput { AccountId=creditAccountId, AccountSource="FIXED", Side="CREDIT", AmountSource=amountSource, Multiplier=1m, RequiresParty=true, MemoTemplate="Credit source document" }
            };
            int ruleId = CreateRuleDraft(sourceType, title, lines, "Legacy two-line rule");
            ApproveAndActivateRule(ruleId);
        }

        private static void InsertLine(SQLiteConnection c, SQLiteTransaction tx, int ruleId, PostingRuleLineInput line)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO PostingRuleLines
(PostingRuleId,LineNo,AccountId,AccountSource,Side,AmountSource,Multiplier,RequiresParty,CostCenterCode,MemoTemplate)
VALUES(@rule,@line,@account,@accountSource,@side,@source,@multiplier,@party,@cost,@memo)", c, tx))
            {
                cmd.Parameters.AddWithValue("@rule", ruleId);
                cmd.Parameters.AddWithValue("@line", line.LineNo);
                cmd.Parameters.AddWithValue("@account", line.AccountId.HasValue ? (object)line.AccountId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@accountSource", line.AccountSource);
                cmd.Parameters.AddWithValue("@side", line.Side);
                cmd.Parameters.AddWithValue("@source", line.AmountSource);
                cmd.Parameters.AddWithValue("@multiplier", line.Multiplier.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party", line.RequiresParty ? 1 : 0);
                cmd.Parameters.AddWithValue("@cost", string.IsNullOrWhiteSpace(line.CostCenterCode) ? (object)DBNull.Value : line.CostCenterCode);
                cmd.Parameters.AddWithValue("@memo", line.MemoTemplate ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        private static void ValidatePostableAccount(int accountId)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM ChartOfAccounts WHERE Id=@id AND IsActive=1 AND IsPostable=1", c))
            {
                cmd.Parameters.AddWithValue("@id", accountId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("حساب انتخاب‌شده فعال و قابل ثبت نیست.");
            }
        }

        private static void Audit(SQLiteConnection c, SQLiteTransaction tx, string action, string entity, int id, string detail)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@user,@action,@entity,@id,@at,@detail)", c, tx))
            {
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@action", action);
                cmd.Parameters.AddWithValue("@entity", entity);
                cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@detail", detail ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}