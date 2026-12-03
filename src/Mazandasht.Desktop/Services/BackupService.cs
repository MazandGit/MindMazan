using System;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Mazandasht.Desktop.Services
{
    public sealed class BackupResult
    {
        public string FilePath { get; set; }
        public string Sha256 { get; set; }
        public long SizeBytes { get; set; }
    }

    /// <summary>Online SQLite backup with integrity verification and retention.</summary>
    public static class BackupService
    {
        public static string GetBackupFolder()
        {
            string configured = GetSetting("BackupFolder");
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mazandasht", "Backups")
                : configured;
        }

        public static void SetBackupFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("مسیر پشتیبان‌گیری الزامی است.");
            string full = Path.GetFullPath(folder.Trim());
            Directory.CreateDirectory(full);
            SetSetting("BackupFolder", full);
        }

        public static int GetKeepPerMonth() { return GetIntSetting("BackupKeepPerMonth", 3, 1, 100); }
        public static int GetMaxCopies() { return GetIntSetting("BackupMaxCopies", 36, 1, 1000); }

        public static void SetRetention(int keepPerMonth, int maxCopies)
        {
            if (keepPerMonth < 1 || keepPerMonth > 100) throw new ArgumentOutOfRangeException(nameof(keepPerMonth));
            if (maxCopies < 1 || maxCopies > 1000) throw new ArgumentOutOfRangeException(nameof(maxCopies));
            SetSetting("BackupKeepPerMonth", keepPerMonth.ToString(CultureInfo.InvariantCulture));
            SetSetting("BackupMaxCopies", maxCopies.ToString(CultureInfo.InvariantCulture));
        }

        public static BackupResult CreateBackup()
        {
            string folder = GetBackupFolder();
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);
            string finalPath = Path.Combine(folder, "mazandasht_" + stamp + ".db");
            string tempPath = finalPath + ".partial";
            try
            {
                using (var source = Database.Open())
                using (var destination = new SQLiteConnection("Data Source=" + tempPath + ";Version=3;Pooling=False;"))
                {
                    destination.Open();
                    source.BackupDatabase(destination, "main", "main", -1, null, 1000);
                }

                if (!VerifyDatabase(tempPath)) throw new InvalidDataException("Backup integrity_check failed.");
                string hash = ComputeSha256(tempPath);
                File.Move(tempPath, finalPath);
                var result = new BackupResult { FilePath = finalPath, Sha256 = hash, SizeBytes = new FileInfo(finalPath).Length };
                RecordHistory(result);
                ApplyRetention(folder);
                return result;
            }
            catch
            {
                if (File.Exists(tempPath)) try { File.Delete(tempPath); } catch { }
                throw;
            }
        }

        /// <summary>
        /// Creates a non-retained pre-migration snapshot beside the active database.
        /// The SHA-256 sidecar is used by the migration rollback path.
        /// </summary>
        public static BackupResult CreateMigrationBackup(string databasePath, int targetVersion)
        {
            if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("مسیر دیتابیس الزامی است.");
            string sourcePath = Path.GetFullPath(databasePath);
            if (!File.Exists(sourcePath) || new FileInfo(sourcePath).Length == 0) return null;

            string folder = Path.Combine(Path.GetDirectoryName(sourcePath), "MigrationBackups");
            Directory.CreateDirectory(folder);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture);
            string finalPath = Path.Combine(folder,
                "pre_migration_v" + targetVersion.ToString("D4", CultureInfo.InvariantCulture) + "_" + stamp + ".db");
            string tempPath = finalPath + ".partial";
            try
            {
                using (var source = new SQLiteConnection("Data Source=" + sourcePath + ";Version=3;Pooling=False;"))
                using (var destination = new SQLiteConnection("Data Source=" + tempPath + ";Version=3;Pooling=False;"))
                {
                    source.Open();
                    destination.Open();
                    source.BackupDatabase(destination, "main", "main", -1, null, 1000);
                }
                if (!VerifyDatabase(tempPath))
                    throw new InvalidDataException("Pre-migration backup failed SQLite integrity_check.");
                string hash = ComputeSha256(tempPath);
                File.Move(tempPath, finalPath);
                File.WriteAllText(finalPath + ".sha256", hash, System.Text.Encoding.ASCII);
                return new BackupResult {
                    FilePath = finalPath,
                    Sha256 = hash,
                    SizeBytes = new FileInfo(finalPath).Length
                };
            }
            catch
            {
                if (File.Exists(tempPath)) try { File.Delete(tempPath); } catch { }
                throw;
            }
        }

        public static BackupResult RestoreBackup(string sourcePath)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("بازیابی دیتابیس فقط برای مدیر اصلی مجاز است.");
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                throw new FileNotFoundException("فایل پشتیبان پیدا نشد.", sourcePath);
            string sourceFull = Path.GetFullPath(sourcePath);
            if (string.Equals(sourceFull, Path.GetFullPath(Database.DatabasePath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فایل دیتابیس جاری را نمی‌توان به‌عنوان نسخه پشتیبان بازیابی کرد.");
            if (!VerifyDatabase(sourceFull) || !HasRequiredSchema(sourceFull))
                throw new InvalidDataException("فایل انتخاب‌شده سالم یا متعلق به ساختار مازندشت نیست.");
            if (!HasAdministrator(sourceFull, Session.Username))
                throw new InvalidDataException("این نسخه پشتیبان حساب مدیر فعلی را ندارد؛ برای جلوگیری از قفل‌شدن دسترسی، بازیابی متوقف شد.");

            int originalUserId = Session.UserId;
            string originalDisplayName = Session.DisplayName;
            var before = CreateBackup();
            string temp = Database.DatabasePath + ".restore.tmp";
            try
            {
                File.Copy(sourceFull, temp, true);
                if (!VerifyDatabase(temp) || !HasRequiredSchema(temp))
                    throw new InvalidDataException("نسخه موقت بازیابی از آزمون سلامت عبور نکرد.");

                SQLiteConnection.ClearAllPools();
                DeleteSidecar(Database.DatabasePath + "-wal");
                DeleteSidecar(Database.DatabasePath + "-shm");
                File.Replace(temp, Database.DatabasePath, null);
                try
                {
                    Database.Initialize();
                    using (var c = Database.Open())
                    {
                        using (var userCmd = new SQLiteCommand("SELECT Id,DisplayName FROM AppUsers WHERE Username=@name AND Role='ADMIN' AND IsActive=1", c))
                        {
                            userCmd.Parameters.AddWithValue("@name", Session.Username);
                            using (var userReader = userCmd.ExecuteReader())
                            {
                                if (!userReader.Read()) throw new InvalidDataException("حساب مدیر فعلی در نسخه بازیابی‌شده پیدا نشد.");
                                Session.UserId = userReader.GetInt32(0);
                                Session.DisplayName = userReader.GetString(1);
                                Session.Role = "ADMIN";
                            }
                        }
                        using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'RESTORE','Database','RESTORE',@t,@d)", c))
                    {
                        cmd.Parameters.AddWithValue("@u", Session.UserId);
                        cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@d", "Restored from " + sourceFull + "; pre-restore backup " + before.FilePath);
                        cmd.ExecuteNonQuery();
                        }
                    }
                }
                catch
                {
                    SQLiteConnection.ClearAllPools();
                    DeleteSidecar(Database.DatabasePath + "-wal");
                    DeleteSidecar(Database.DatabasePath + "-shm");
                    File.Copy(before.FilePath, Database.DatabasePath, true);
                    Session.UserId = originalUserId;
                    Session.DisplayName = originalDisplayName;
                    Session.Role = "ADMIN";
                    throw;
                }
                return before;
            }
            finally
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            }
        }

        private static bool HasAdministrator(string path, string username)
        {
            using (var c = new SQLiteConnection("Data Source=" + Path.GetFullPath(path) + ";Version=3;Read Only=True;Pooling=False;"))
            {
                c.Open();
                using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM AppUsers WHERE Username=@u AND Role='ADMIN' AND IsActive=1", c))
                {
                    cmd.Parameters.AddWithValue("@u", username ?? "");
                    return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
                }
            }
        }

        private static bool HasRequiredSchema(string path)
        {
            using (var c = new SQLiteConnection("Data Source=" + Path.GetFullPath(path) + ";Version=3;Read Only=True;Pooling=False;"))
            {
                c.Open();
                using (var cmd = new SQLiteCommand(@"SELECT COUNT(*) FROM sqlite_master WHERE type='table'
AND name IN ('AppUsers','Documents','WeighTickets','AppSettings','UserKeys')", c))
                    return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 5;
            }
        }

        private static void DeleteSidecar(string path)
        {
            if (File.Exists(path)) try { File.Delete(path); } catch { }
        }

        public static bool VerifyDatabase(string path)
        {
            if (!File.Exists(path)) return false;
            using (var c = new SQLiteConnection("Data Source=" + Path.GetFullPath(path) + ";Version=3;Read Only=True;Pooling=False;"))
            {
                c.Open();
                using (var cmd = new SQLiteCommand("PRAGMA integrity_check;", c))
                    return string.Equals(Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture), "ok", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string ComputeSha256(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static void RecordHistory(BackupResult result)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"INSERT INTO BackupHistory(BackupPath,Sha256,CreatedAt,Result)
VALUES(@p,@h,@t,'SUCCESS')", c))
            {
                cmd.Parameters.AddWithValue("@p", result.FilePath);
                cmd.Parameters.AddWithValue("@h", result.Sha256);
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.ExecuteNonQuery();
            }
        }

        private static void ApplyRetention(string folder)
        {
            int perMonth = GetKeepPerMonth();
            int maxTotal = GetMaxCopies();
            var files = new DirectoryInfo(folder).GetFiles("mazandasht_*.db")
                .OrderByDescending(x => x.LastWriteTimeUtc).ToList();
            var monthCounts = new System.Collections.Generic.Dictionary<string, int>();
            int kept = 0;
            foreach (var file in files)
            {
                string month = file.LastWriteTime.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                int count;
                monthCounts.TryGetValue(month, out count);
                if (count < perMonth && kept < maxTotal)
                {
                    monthCounts[month] = count + 1;
                    kept++;
                    continue;
                }
                try { file.Delete(); } catch { /* A locked backup is retained; never fail a successful new backup. */ }
            }
        }

        private static string GetSetting(string key)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                var value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        private static int GetIntSetting(string key, int fallback, int min, int max)
        {
            int value;
            return int.TryParse(GetSetting(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= min && value <= max
                ? value : fallback;
        }

        private static void SetSetting(string key, string value)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("INSERT OR REPLACE INTO AppSettings(SettingKey,SettingValue) VALUES(@k,@v)", c))
            { cmd.Parameters.AddWithValue("@k", key); cmd.Parameters.AddWithValue("@v", value); cmd.ExecuteNonQuery(); }
        }
    }
}
