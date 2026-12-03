using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    public sealed class CostCenterOption
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string CostCenterType { get; set; }
        public override string ToString() { return Code + " — " + Title; }
    }

    public sealed class WorkGroupCostCenterRow
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string CostCenterCode { get; set; }
    }

    public sealed class ExpenseCategoryAccountRow
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string LedgerAccountCode { get; set; }
    }

    public static class CostCenterService
    {
        public static IList<CostCenterOption> GetActiveCostCenters()
        {
            var rows = new List<CostCenterOption>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,Code,Title,CostCenterType FROM CostCenters WHERE IsActive=1 ORDER BY Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new CostCenterOption { Id=r.GetInt32(0), Code=r.GetString(1), Title=r.GetString(2), CostCenterType=r.GetString(3) });
            return rows;
        }

        public static IList<WorkGroupCostCenterRow> GetWorkGroupMappings()
        {
            var rows = new List<WorkGroupCostCenterRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,Code,Title,COALESCE(CostCenterCode,'') FROM WorkGroups WHERE IsActive=1 ORDER BY Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new WorkGroupCostCenterRow { Id=r.GetInt32(0), Code=r.GetString(1), Title=r.GetString(2), CostCenterCode=r.GetString(3) });
            return rows;
        }

        public static IList<ExpenseCategoryAccountRow> GetExpenseCategoryMappings()
        {
            var rows = new List<ExpenseCategoryAccountRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,Code,Title,COALESCE(LedgerAccountCode,'') FROM ExpenseCategories WHERE IsActive=1 ORDER BY Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new ExpenseCategoryAccountRow { Id=r.GetInt32(0), Code=r.GetString(1), Title=r.GetString(2), LedgerAccountCode=r.GetString(3) });
            return rows;
        }

        public static int Create(string code, string title, string type, string notes)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("تعریف مرکز هزینه فقط برای مدیر اصلی مجاز است.");
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title)) throw new ArgumentException("کد و عنوان مرکز هزینه الزامی است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT INTO CostCenters(Code,Title,CostCenterType,IsActive,Notes,CreatedAt,CreatedBy)
VALUES(@code,@title,@type,1,@notes,@at,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", code.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@title", title.Trim());
                    cmd.Parameters.AddWithValue("@type", string.IsNullOrWhiteSpace(type) ? "OPERATIONS" : type.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@notes", notes ?? "");
                    cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }
                int id = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                Audit(c, tx, "COST_CENTER_CREATE", "CostCenter", id, code.Trim());
                tx.Commit();
                return id;
            }
        }

        public static void AssignWorkGroup(int workGroupId, string costCenterCode)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER") throw new UnauthorizedAccessException("تخصیص مرکز هزینه به گروه کاری فقط برای مدیر یا سرپرست مجاز است.");
            if (workGroupId <= 0 || string.IsNullOrWhiteSpace(costCenterCode)) throw new ArgumentException("گروه کاری و مرکز هزینه الزامی است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureActiveCostCenter(c, tx, costCenterCode);
                using (var cmd = new SQLiteCommand("UPDATE WorkGroups SET CostCenterCode=@code WHERE Id=@id AND IsActive=1", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", costCenterCode.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@id", workGroupId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("گروه کاری فعال پیدا نشد.");
                }
                Audit(c, tx, "WORKGROUP_COST_CENTER_ASSIGN", "WorkGroup", workGroupId, costCenterCode.Trim());
                tx.Commit();
            }
        }

        public static void AssignExpenseCategoryAccount(int expenseCategoryId, string accountCode)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("تخصیص حساب به سرفصل هزینه فقط برای مدیر اصلی مجاز است.");
            if (expenseCategoryId <= 0 || string.IsNullOrWhiteSpace(accountCode)) throw new ArgumentException("سرفصل هزینه و کد حساب الزامی است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM ChartOfAccounts WHERE AccountCode=@code AND IsActive=1 AND IsPostable=1", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", accountCode.Trim());
                    if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1) throw new InvalidOperationException("کد حساب فعال و قابل ثبت پیدا نشد.");
                }
                using (var cmd = new SQLiteCommand("UPDATE ExpenseCategories SET LedgerAccountCode=@code WHERE Id=@id AND IsActive=1", c, tx))
                {
                    cmd.Parameters.AddWithValue("@code", accountCode.Trim());
                    cmd.Parameters.AddWithValue("@id", expenseCategoryId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سرفصل هزینه فعال پیدا نشد.");
                }
                Audit(c, tx, "EXPENSE_CATEGORY_ACCOUNT_ASSIGN", "ExpenseCategory", expenseCategoryId, accountCode.Trim());
                tx.Commit();
            }
        }

        public static void ValidateActiveCode(string costCenterCode)
        {
            if (string.IsNullOrWhiteSpace(costCenterCode)) return;
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM CostCenters WHERE Code=@code AND IsActive=1", c))
            {
                cmd.Parameters.AddWithValue("@code", costCenterCode.Trim());
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("مرکز هزینه فعال با کد " + costCenterCode + " پیدا نشد.");
            }
        }

        internal static void EnsureActiveCostCenter(SQLiteConnection c, SQLiteTransaction tx, string code)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM CostCenters WHERE Code=@code AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@code", code.Trim());
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("مرکز هزینه فعال پیدا نشد: " + code);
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
