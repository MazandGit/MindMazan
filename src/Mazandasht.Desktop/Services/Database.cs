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
            using (var c = Open())
            {
                using (var pragma = new SQLiteCommand("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;", c)) pragma.ExecuteNonQuery();
                var sql = @"
CREATE TABLE IF NOT EXISTS NumberSequences(SequenceKey TEXT PRIMARY KEY, LastValue INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS AppSettings(SettingKey TEXT PRIMARY KEY, SettingValue TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS BackupHistory(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, BackupPath TEXT NOT NULL, Sha256 TEXT NOT NULL,
 CreatedAt TEXT NOT NULL, Result TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS AppUsers(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Username TEXT NOT NULL COLLATE NOCASE UNIQUE,
 DisplayName TEXT NOT NULL, Role TEXT NOT NULL, PasswordSalt BLOB NOT NULL, PasswordHash BLOB NOT NULL,
 Iterations INTEGER NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS UserKeys(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, KeyHash BLOB NOT NULL,
 KeyPrefix TEXT NOT NULL, CreatedAt TEXT NOT NULL, CreatedBy INTEGER NOT NULL,
 RevokedAt TEXT NULL, FOREIGN KEY(UserId) REFERENCES AppUsers(Id),
 FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE UNIQUE INDEX IF NOT EXISTS UX_UserKeys_Active ON UserKeys(UserId) WHERE RevokedAt IS NULL;
CREATE TABLE IF NOT EXISTS Parties(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
 NationalId TEXT, Phone TEXT, Address TEXT, IsActive INTEGER NOT NULL DEFAULT 1,
 CreatedAt TEXT NOT NULL, CreatedBy INTEGER NULL, FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id));
CREATE TABLE IF NOT EXISTS Banks(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
 IsActive INTEGER NOT NULL DEFAULT 1, IsSystemDefault INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS ProductGroups(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
 ParentId INTEGER NULL, IsActive INTEGER NOT NULL DEFAULT 1, IsSystemDefault INTEGER NOT NULL DEFAULT 1,
 FOREIGN KEY(ParentId) REFERENCES ProductGroups(Id));
CREATE TABLE IF NOT EXISTS Products(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
 GroupId INTEGER NOT NULL, BaseUnit TEXT NOT NULL DEFAULT 'kg', IsActive INTEGER NOT NULL DEFAULT 1,
 FOREIGN KEY(GroupId) REFERENCES ProductGroups(Id));
CREATE TABLE IF NOT EXISTS OperationTypes(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL,
 Category TEXT NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1, IsSystemDefault INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS Documents(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, DocumentNo TEXT NOT NULL UNIQUE, DocumentType TEXT NOT NULL,
 DocumentDate TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'REVIEW', PartyId INTEGER NULL,
 AmountRial INTEGER NOT NULL DEFAULT 0, Notes TEXT, CreatedBy INTEGER NOT NULL,
 CreatedAt TEXT NOT NULL, ApprovedBy INTEGER NULL, ApprovedAt TEXT NULL,
 IdempotencyKey TEXT NOT NULL UNIQUE,
 FOREIGN KEY(PartyId) REFERENCES Parties(Id),
 FOREIGN KEY(CreatedBy) REFERENCES AppUsers(Id),
 FOREIGN KEY(ApprovedBy) REFERENCES AppUsers(Id));
CREATE TABLE IF NOT EXISTS WeighTickets(
 DocumentId INTEGER PRIMARY KEY, VehicleNo TEXT, DriverName TEXT, ProductId INTEGER NULL,
 GrossKg TEXT NOT NULL, TareKg TEXT NOT NULL, NetKg TEXT NOT NULL,
 FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE RESTRICT,
 FOREIGN KEY(ProductId) REFERENCES Products(Id));
CREATE TABLE IF NOT EXISTS AuditEvents(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, ActorUserId INTEGER NULL, Action TEXT NOT NULL,
 EntityType TEXT NOT NULL, EntityId TEXT, EventAt TEXT NOT NULL, Details TEXT,
 FOREIGN KEY(ActorUserId) REFERENCES AppUsers(Id));
CREATE VIEW IF NOT EXISTS WeighMoneyRows AS
SELECT d.Id,d.DocumentNo,d.DocumentDate,d.DocumentType,d.Status,d.PartyId,
       COALESCE(p.Name,'حساب کل درآمد باسکول') AS AccountName,d.AmountRial,d.Notes,
       CASE d.DocumentType WHEN 'WT_TIP' THEN 'انعام' WHEN 'WT_PAY' THEN 'پرداخت انعام'
         WHEN 'WT_CASH' THEN 'درآمد تسویه‌شده' WHEN 'WT_DUE' THEN 'درآمد به حساب طرف'
         WHEN 'WT_COLLECT' THEN 'وصول درآمد' END AS Operation
FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId
WHERE d.DocumentType IN ('WT_TIP','WT_PAY','WT_CASH','WT_DUE','WT_COLLECT');
CREATE VIEW IF NOT EXISTS WeighMoneyBalances AS
SELECT PartyId,AccountName,
 SUM(CASE WHEN DocumentType='WT_TIP' THEN 1 ELSE 0 END) AS TipCount,
 SUM(CASE WHEN DocumentType='WT_TIP' THEN AmountRial ELSE 0 END) AS Tips,
 SUM(CASE WHEN DocumentType='WT_PAY' THEN AmountRial ELSE 0 END) AS Paid,
 SUM(CASE DocumentType WHEN 'WT_TIP' THEN AmountRial WHEN 'WT_PAY' THEN -AmountRial ELSE 0 END) AS Payable,
 SUM(CASE WHEN DocumentType='WT_CASH' THEN AmountRial ELSE 0 END) AS DirectIncome,
 SUM(CASE WHEN DocumentType='WT_DUE' THEN AmountRial ELSE 0 END) AS BilledIncome,
 SUM(CASE WHEN DocumentType='WT_COLLECT' THEN AmountRial ELSE 0 END) AS Collected,
 SUM(CASE DocumentType WHEN 'WT_DUE' THEN AmountRial WHEN 'WT_COLLECT' THEN -AmountRial ELSE 0 END) AS Receivable
FROM WeighMoneyRows WHERE Status='APPROVED' GROUP BY PartyId,AccountName;
CREATE TRIGGER IF NOT EXISTS GuardWeighMoneyInput BEFORE INSERT ON Documents
WHEN NEW.DocumentType IN ('WT_TIP','WT_PAY','WT_CASH','WT_DUE','WT_COLLECT')
 AND (NEW.AmountRial<=0 OR typeof(NEW.AmountRial)<>'integer' OR NEW.Status<>'REVIEW'
 OR ((NEW.DocumentType='WT_CASH') <> (NEW.PartyId IS NULL)))
BEGIN SELECT RAISE(ABORT,'مبلغ، طرف حساب یا وضعیت سند نامعتبر است'); END;
CREATE TRIGGER IF NOT EXISTS GuardWeighSettlement BEFORE UPDATE OF Status ON Documents
WHEN NEW.Status='APPROVED' AND OLD.Status='REVIEW' AND NEW.DocumentType IN ('WT_PAY','WT_COLLECT')
 AND NEW.AmountRial>COALESCE((SELECT CASE NEW.DocumentType WHEN 'WT_PAY' THEN Payable ELSE Receivable END
 FROM WeighMoneyBalances WHERE PartyId=NEW.PartyId),0)
BEGIN SELECT RAISE(ABORT,'مبلغ تسویه از مانده قطعی طرف حساب بیشتر است'); END;
CREATE INDEX IF NOT EXISTS IX_Documents_Status_Date ON Documents(Status, DocumentDate);
CREATE INDEX IF NOT EXISTS IX_Parties_Name ON Parties(Name);
";
                using (var cmd = new SQLiteCommand(sql, c)) cmd.ExecuteNonQuery();
                SeedCatalogs(c);
            }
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
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId WHERE date(d.DocumentDate)=date('now','localtime')", c))
                    stats.TodayWeighTickets = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties WHERE IsActive=1", c))
                    stats.ActiveParties = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Banks WHERE IsActive=1", c))
                    stats.ActiveBanks = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand("SELECT NetKg FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId WHERE date(d.DocumentDate)=date('now','localtime')", c))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) { decimal value; if (decimal.TryParse(r.GetString(0), NumberStyles.Number, CultureInfo.InvariantCulture, out value)) stats.TodayNetKg += value; }
            }
            return stats;
        }
    }
}
