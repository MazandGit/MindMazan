using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using Mazandasht.Desktop.Models;

namespace Mazandasht.Desktop.Services
{
    public static class Database
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mazandasht");
        public static string DatabasePath { get { return Path.Combine(Folder, "mazandasht.db"); } }

        public static SQLiteConnection Open()
        {
            var connection = new SQLiteConnection("Data Source=" + DatabasePath + ";Version=3;Foreign Keys=True;Pooling=True;");
            connection.Open();
            using (var cmd = new SQLiteCommand("PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;", connection)) cmd.ExecuteNonQuery();
            return connection;
        }

        public static void Initialize()
        {
            Directory.CreateDirectory(Folder);
            string rollbackMarker = DatabasePath + ".rollback-required";
            if (File.Exists(rollbackMarker))
            {
                string detail = File.ReadAllText(rollbackMarker);
                throw new InvalidOperationException(
                    "پایگاه داده به نسخه قبلی بازگردانده شده است. برای جلوگیری از اجرای مجدد Migration، ابتدا نسخه سازگار قبلی نرم‌افزار را اجرا کنید.\n" + detail);
            }

            using (var c = Open())
            {
                using (var pragma = new SQLiteCommand("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;", c))
                    pragma.ExecuteNonQuery();
            }

            MigrationRunner.ApplyPending(DatabasePath, version =>
                BackupService.CreateMigrationBackup(DatabasePath, version).FilePath);

            using (var c = Open())
                SeedCatalogs(c);
        }

        private static void SeedCatalogs(SQLiteConnection c)
        {
            using (var tx = c.BeginTransaction())
            {
                string[,] banks = {
                    {"BANK001","بانک ملی"},{"BANK002","بانک صادرات"},{"BANK003","بانک ملت"},
                    {"BANK004","بانک تجارت"},{"BANK005","بانک سپه"},{"BANK006","بانک کشاورزی"},
                    {"BANK007","بانک سامان"},{"BANK008","بانک پاسارگاد"}
                };
                for (int i = 0; i < banks.GetLength(0); i++)
                    using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO Banks(Code,Name) VALUES(@c,@n)", c, tx))
                    { cmd.Parameters.AddWithValue("@c", banks[i,0]); cmd.Parameters.AddWithValue("@n", banks[i,1]); cmd.ExecuteNonQuery(); }

                string[,] groups = { {"PG001","مرکبات"},{"PG002","برنج و شالی"},{"PG003","سایر محصولات زراعی"},{"PG004","سایر محصولات باغی"} };
                for (int i = 0; i < groups.GetLength(0); i++)
                    using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO ProductGroups(Code,Name) VALUES(@c,@n)", c, tx))
                    { cmd.Parameters.AddWithValue("@c", groups[i,0]); cmd.Parameters.AddWithValue("@n", groups[i,1]); cmd.ExecuteNonQuery(); }

                string[,] ops = {
                    {"OP01","واریز","BANK"},{"OP02","برداشت","BANK"},{"OP03","کارمزد","BANK"},
                    {"OP04","اصلاحی","BANK"},{"OP05","برگشت اصلاحی","BANK"},{"OP06","پاس چک","CHEQUE"},
                    {"OP07","وصول چک","CHEQUE"},{"OP08","انتقال بین حساب‌ها","BANK"},
                    {"OP09","ورود بار","WEIGH"},{"OP10","خروج بار","WEIGH"},
                    {"OP11","خرید","PURCHASE"},{"OP12","فروش","SALE"},{"OP13","سورتینگ","SORTING"},
                    {"OP14","ورود انبار","INVENTORY"},{"OP15","خروج انبار","INVENTORY"}
                };
                for (int i = 0; i < ops.GetLength(0); i++)
                    using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO OperationTypes(Code,Name,Category) VALUES(@c,@n,@g)", c, tx))
                    { cmd.Parameters.AddWithValue("@c", ops[i,0]); cmd.Parameters.AddWithValue("@n", ops[i,1]); cmd.Parameters.AddWithValue("@g", ops[i,2]); cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
        }

        public static bool HasAdministrator()
        {
            using (var c = Open()) using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM AppUsers WHERE Role='ADMIN' AND IsActive=1", c))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }

        public static void CreateAdministrator(string username, string displayName, string password)
        {
            var salt = SecurityService.NewSalt();
            var hash = SecurityService.HashPassword(password, salt, SecurityService.DefaultIterations);
            using (var c = Open()) using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT INTO AppUsers(Username,DisplayName,Role,PasswordSalt,PasswordHash,Iterations,CreatedAt)
VALUES(@u,@d,'ADMIN',@s,@h,@i,@t)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", username.Trim());
                    cmd.Parameters.AddWithValue("@d", displayName.Trim());
                    cmd.Parameters.AddWithValue("@s", salt);
                    cmd.Parameters.AddWithValue("@h", hash);
                    cmd.Parameters.AddWithValue("@i", SecurityService.DefaultIterations);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        public static UserCredential FindUser(string username)
        {
            using (var c = Open()) using (var cmd = new SQLiteCommand(@"SELECT Id,Username,DisplayName,Role,PasswordSalt,PasswordHash,Iterations
FROM AppUsers WHERE Username=@u AND IsActive=1", c))
            {
                cmd.Parameters.AddWithValue("@u", username.Trim());
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new UserCredential {
                        Id = r.GetInt32(0), Username = r.GetString(1), DisplayName = r.GetString(2),
                        Role = r.GetString(3), Salt = (byte[])r["PasswordSalt"],
                        Hash = (byte[])r["PasswordHash"], Iterations = r.GetInt32(6)
                    };
                }
            }
        }

        public static string CreateParty(string name, string nationalId, string phone, string address)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("نام شخص الزامی است.");
            using (var c = Open()) using (var tx = c.BeginTransaction())
            {
                long next;
                using (var cmd = new SQLiteCommand("SELECT COALESCE(MAX(Id),0)+1 FROM Parties", c, tx))
                    next = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                string code = "P" + next.ToString("D6", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"INSERT INTO Parties(Code,Name,NationalId,Phone,Address,CreatedAt,CreatedBy)
VALUES(@c,@n,@m,@p,@a,@t,@u)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@c", code);
                    cmd.Parameters.AddWithValue("@n", name.Trim());
                    cmd.Parameters.AddWithValue("@m", (object)(nationalId ?? "").Trim());
                    cmd.Parameters.AddWithValue("@p", (object)(phone ?? "").Trim());
                    cmd.Parameters.AddWithValue("@a", (object)(address ?? "").Trim());
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return code;
            }
        }

        public static List<PartyRow> GetParties()
        {
            var list = new List<PartyRow>();
            using (var c = Open()) using (var cmd = new SQLiteCommand("SELECT Id,Code,Name,NationalId,Phone,Address,IsActive FROM Parties ORDER BY Name", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new PartyRow { Id=r.GetInt32(0), Code=r.GetString(1), Name=r.GetString(2),
                    NationalId=r.IsDBNull(3)?"":r.GetString(3), Phone=r.IsDBNull(4)?"":r.GetString(4),
                    Address=r.IsDBNull(5)?"":r.GetString(5), Status=r.GetInt32(6)==1?"فعال":"غیرفعال" });
            return list;
        }

        public static List<CatalogRow> GetBanks()
        {
            var list = new List<CatalogRow>();
            using (var c = Open()) using (var cmd = new SQLiteCommand("SELECT Id,Code,Name FROM Banks WHERE IsActive=1 ORDER BY Name", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new CatalogRow { Id=r.GetInt32(0), Code=r.GetString(1), Name=r.GetString(2), Category="بانک" });
            return list;
        }

        public static List<CatalogRow> GetOperationTypes()
        {
            var list = new List<CatalogRow>();
            using (var c = Open()) using (var cmd = new SQLiteCommand("SELECT Id,Code,Name,Category FROM OperationTypes WHERE IsActive=1 ORDER BY Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new CatalogRow { Id=r.GetInt32(0), Code=r.GetString(1), Name=r.GetString(2), Category=r.GetString(3) });
            return list;
        }

        public static DashboardStats GetDashboardStats()
        {
            var stats = new DashboardStats();
            using (var c = Open())
            {
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Documents WHERE Status='REVIEW'", c))
                    stats.PendingDocuments = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"SELECT COUNT(*) FROM (
 SELECT d.Id FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId
 WHERE date(d.DocumentDate)=date('now','localtime')
 UNION ALL
 SELECT d.Id FROM WeighbridgeOperations wo INNER JOIN Documents d ON d.Id=wo.SourceDocumentId
 WHERE date(d.DocumentDate)=date('now','localtime')
)", c))
                    stats.TodayWeighTickets = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties WHERE IsActive=1", c))
                    stats.ActiveParties = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Banks WHERE IsActive=1", c))
                    stats.ActiveBanks = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"SELECT NetKg FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId
WHERE date(d.DocumentDate)=date('now','localtime')
UNION ALL
SELECT wo.NetWeightKg FROM WeighbridgeOperations wo INNER JOIN Documents d ON d.Id=wo.SourceDocumentId
WHERE date(d.DocumentDate)=date('now','localtime')", c))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) { decimal value; if (decimal.TryParse(Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) stats.TodayNetKg += value; }
            }
            return stats;
        }
    }
}
