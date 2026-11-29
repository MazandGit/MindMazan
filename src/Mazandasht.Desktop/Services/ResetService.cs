using System;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    public sealed class ResetPreview
    {
        public int Documents { get; set; }
        public int WeighTickets { get; set; }
        public int Parties { get; set; }
        public int Products { get; set; }
        public int ProductGroups { get; set; }
        public int Banks { get; set; }
        public int OperationTypes { get; set; }
        public int Users { get; set; }
    }

    /// <summary>Administrator-only reset with mandatory backup and exact confirmation phrase.</summary>
    public static class ResetService
    {
        public static ResetPreview GetPreview()
        {
            var p = new ResetPreview();
            using (var c = Database.Open())
            {
                p.Documents = Count(c, "Documents");
                p.WeighTickets = Count(c, "WeighTickets");
                p.Parties = Count(c, "Parties");
                p.Products = Count(c, "Products");
                p.ProductGroups = Count(c, "ProductGroups");
                p.Banks = Count(c, "Banks");
                p.OperationTypes = Count(c, "OperationTypes");
                p.Users = Count(c, "AppUsers");
            }
            return p;
        }

        public static string RequiredPhrase(bool factoryReset)
        {
            return factoryReset ? "FACTORY RESET MAZANDASHT" : "CLEAR OPERATIONAL DATA";
        }

        public static BackupResult Execute(bool factoryReset, string confirmation, ResetPreview expectedPreview)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("پاکسازی فقط برای مدیر اصلی مجاز است.");
            string expected = RequiredPhrase(factoryReset);
            if (!string.Equals(confirmation ?? "", expected, StringComparison.Ordinal))
                throw new InvalidOperationException("عبارت تأیید دقیقاً مطابق متن نمایش‌داده‌شده نیست.");

            // The current database is backed up and integrity-checked before any deletion.
            var backup = BackupService.CreateBackup();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                var current = GetPreview(c, tx);
                if (!SamePreview(current, expectedPreview))
                    throw new InvalidOperationException("داده‌ها پس از پیش‌نمایش تغییر کرده‌اند. پیش‌نمایش را تازه‌سازی و دوباره تأیید کنید.");

                ExecuteDelete(c, tx, "DELETE FROM WeighTickets");
                ExecuteDelete(c, tx, "DELETE FROM Documents");
                ExecuteDelete(c, tx, "DELETE FROM Parties");

                if (factoryReset)
                {
                    ExecuteDelete(c, tx, "DELETE FROM Products");
                    using (var cmd = new SQLiteCommand("UPDATE ProductGroups SET IsActive=0 WHERE IsSystemDefault=0", c, tx)) cmd.ExecuteNonQuery();
                    using (var cmd = new SQLiteCommand("UPDATE Banks SET IsActive=0 WHERE IsSystemDefault=0", c, tx)) cmd.ExecuteNonQuery();
                    using (var cmd = new SQLiteCommand("UPDATE OperationTypes SET IsActive=0 WHERE IsSystemDefault=0", c, tx)) cmd.ExecuteNonQuery();
                    using (var cmd = new SQLiteCommand("UPDATE UserKeys SET RevokedAt=@t WHERE UserId<>@admin AND RevokedAt IS NULL", c, tx))
                    { cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture)); cmd.Parameters.AddWithValue("@admin", Session.UserId); cmd.ExecuteNonQuery(); }
                    using (var cmd = new SQLiteCommand("UPDATE AppUsers SET IsActive=0 WHERE Id<>@admin", c, tx))
                    { cmd.Parameters.AddWithValue("@admin", Session.UserId); cmd.ExecuteNonQuery(); }
                    ExecuteDelete(c, tx, "DELETE FROM NumberSequences");
                }

                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'Database','RESET',@t,@d)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@a", factoryReset ? "FACTORY_RESET" : "CLEAR_OPERATIONAL_DATA");
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@d", "Pre-reset backup: " + backup.FilePath + "; SHA256=" + backup.Sha256);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            return backup;
        }

        private static ResetPreview GetPreview(SQLiteConnection c, SQLiteTransaction tx)
        {
            return new ResetPreview {
                Documents=Count(c,tx,"Documents"), WeighTickets=Count(c,tx,"WeighTickets"),
                Parties=Count(c,tx,"Parties"), Products=Count(c,tx,"Products"),
                ProductGroups=Count(c,tx,"ProductGroups"), Banks=Count(c,tx,"Banks"),
                OperationTypes=Count(c,tx,"OperationTypes"), Users=Count(c,tx,"AppUsers")
            };
        }

        private static bool SamePreview(ResetPreview a, ResetPreview b)
        {
            return a != null && b != null && a.Documents==b.Documents && a.WeighTickets==b.WeighTickets &&
                a.Parties==b.Parties && a.Products==b.Products && a.ProductGroups==b.ProductGroups &&
                a.Banks==b.Banks && a.OperationTypes==b.OperationTypes && a.Users==b.Users;
        }

        private static int Count(SQLiteConnection c, SQLiteTransaction tx, string table)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM " + table, c, tx))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static void ExecuteDelete(SQLiteConnection c, SQLiteTransaction tx, string sql, int? adminId = null)
        {
            using (var cmd = new SQLiteCommand(sql, c, tx))
            {
                if (adminId.HasValue) cmd.Parameters.AddWithValue("@admin", adminId.Value);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
