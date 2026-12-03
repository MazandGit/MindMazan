using System;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    internal static class WorkforceOverheadAccountingService
    {
        internal static void CreateExpenseDocumentForPool(SQLiteConnection c, SQLiteTransaction tx,
            int poolId, int sheetId, string expenseCode, long amountRial)
        {
            int categoryId;
            string ledgerAccountCode;
            using (var cmd = new SQLiteCommand("SELECT Id,COALESCE(LedgerAccountCode,'') FROM ExpenseCategories WHERE Code=@code AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@code", expenseCode.Trim());
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("دسته هزینه فعال پیدا نشد: " + expenseCode);
                    categoryId = r.GetInt32(0);
                    ledgerAccountCode = r.GetString(1);
                }
            }
            if (string.IsNullOrWhiteSpace(ledgerAccountCode)) throw new InvalidOperationException("برای دسته هزینه " + expenseCode + " حساب دفتر کل تعیین نشده است.");
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM ChartOfAccounts WHERE AccountCode=@code AND IsActive=1 AND IsPostable=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@code", ledgerAccountCode);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("حساب دفتر کل متصل به دسته هزینه فعال یا قابل ثبت نیست: " + ledgerAccountCode);
            }

            string workDate;
            using (var cmd = new SQLiteCommand("SELECT WorkDate FROM WorkforceDailySheets WHERE Id=@id", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", sheetId);
                workDate = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
            if (string.IsNullOrWhiteSpace(workDate)) throw new InvalidOperationException("تاریخ برگه کارکرد پیدا نشد.");
            DateTime workDateValue = DateTime.ParseExact(workDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            long distributionTotal;
            int distributionCount;
            using (var cmd = new SQLiteCommand("SELECT COALESCE(SUM(AmountRial),0),COUNT(*) FROM DailyOverheadDistributions WHERE OverheadPoolId=@pool", c, tx))
            {
                cmd.Parameters.AddWithValue("@pool", poolId);
                using (var r = cmd.ExecuteReader())
                {
                    r.Read();
                    distributionTotal = r.GetInt64(0);
                    distributionCount = r.GetInt32(1);
                }
            }
            if (distributionCount == 0 || distributionTotal != amountRial)
                throw new InvalidOperationException("جمع تسهیم سربار با مبلغ اصلی برابر نیست؛ سند هزینه ساخته نشد.");

            int year = new PersianCalendar().GetYear(workDateValue);
            string documentNo = NextDocumentNo(c, tx, "WORKFORCE_OVERHEAD", year);
            int documentId;
            using (var cmd = new SQLiteCommand(@"INSERT INTO Documents
(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,'WORKFORCE_OVERHEAD',@date,'REVIEW',NULL,@amount,@notes,@user,@at,@key)", c, tx))
            {
                cmd.Parameters.AddWithValue("@no", documentNo);
                cmd.Parameters.AddWithValue("@date", workDate);
                cmd.Parameters.AddWithValue("@amount", amountRial);
                cmd.Parameters.AddWithValue("@notes", "سربار روز " + workDate + " · دسته " + expenseCode);
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            documentId = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);

            using (var cmd = new SQLiteCommand(@"INSERT INTO ExpenseDocuments
(DocumentId,ExpenseCategoryId,PayeePartyId,AmountRial,PaymentMethod,CostCenterCode,Treatment,Description)
VALUES(@doc,@category,NULL,@amount,'UNPAID',NULL,'COMPANY_EXPENSE',@description)", c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                cmd.Parameters.AddWithValue("@category", categoryId);
                cmd.Parameters.AddWithValue("@amount", amountRial);
                cmd.Parameters.AddWithValue("@description", "تسهیم سربار روز " + workDate + " · " + expenseCode);
                cmd.ExecuteNonQuery();
            }

            var distributions = new System.Collections.Generic.List<Tuple<long,string,string,string>>();
            using (var cmd = new SQLiteCommand(@"SELECT d.AmountRial,d.CostCenterCode,g.Code,g.Title
FROM DailyOverheadDistributions d JOIN WorkGroups g ON g.Id=d.WorkGroupId
WHERE d.OverheadPoolId=@pool ORDER BY g.Code", c, tx))
            {
                cmd.Parameters.AddWithValue("@pool", poolId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) distributions.Add(Tuple.Create(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3)));
            }
            int lineNo = 0;
            foreach (var distribution in distributions)
            {
                lineNo++;
                CostCenterService.EnsureActiveCostCenter(c, tx, distribution.Item2);
                using (var insert = new SQLiteCommand(@"INSERT INTO ExpenseLines
(ExpenseDocumentId,LineNo,ExpenseCategoryId,Description,AmountRial,CostCenterCode)
VALUES(@doc,@line,@category,@description,@amount,@cost)", c, tx))
                {
                    insert.Parameters.AddWithValue("@doc", documentId);
                    insert.Parameters.AddWithValue("@line", lineNo);
                    insert.Parameters.AddWithValue("@category", categoryId);
                    insert.Parameters.AddWithValue("@description", "سهم گروه " + distribution.Item3 + " · " + distribution.Item4);
                    insert.Parameters.AddWithValue("@amount", distribution.Item1);
                    insert.Parameters.AddWithValue("@cost", distribution.Item2);
                    insert.ExecuteNonQuery();
                }
            }
            using (var cmd = new SQLiteCommand("UPDATE DailyOverheadPools SET ExpenseDocumentId=@doc WHERE Id=@pool", c, tx))
            {
                cmd.Parameters.AddWithValue("@doc", documentId);
                cmd.Parameters.AddWithValue("@pool", poolId);
                if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("پیوند سربار به سند هزینه ذخیره نشد.");
            }
        }

        private static string NextDocumentNo(SQLiteConnection c, SQLiteTransaction tx, string type, int year)
        {
            string key = "DOC:" + type + ":" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@key,0)", c, tx))
            { cmd.Parameters.AddWithValue("@key", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@key", c, tx))
            { cmd.Parameters.AddWithValue("@key", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@key", c, tx))
            {
                cmd.Parameters.AddWithValue("@key", key);
                return type + "-" + year.ToString(CultureInfo.InvariantCulture) + "-" +
                    Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture).ToString("D6", CultureInfo.InvariantCulture);
            }
        }
    }
}
