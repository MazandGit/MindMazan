using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Mazandasht.Desktop.Services
{
    public sealed class AppliedMigration
    {
        public int Version { get; set; }
        public string Name { get; set; }
        public string AppliedAt { get; set; }
        public string ScriptSha256 { get; set; }
    }

    public sealed class MigrationApplyResult
    {
        public int PreviousVersion { get; set; }
        public int CurrentVersion { get; set; }
        public IList<int> AppliedVersions { get; set; }
        public IList<string> BackupPaths { get; set; }
    }

    /// <summary>
    /// Applies embedded, immutable SQLite migrations one transaction at a time.
    /// Existing databases are backed up before each schema change.
    /// </summary>
    public static class MigrationRunner
    {
        private sealed class Definition
        {
            public int Version;
            public string Name;
            public string ResourceFile;
        }

        private static readonly Definition[] Definitions = {
            new Definition { Version = 1, Name = "Foundation baseline", ResourceFile = "0001_foundation.sql" },
            new Definition { Version = 2, Name = "Weighbridge, workforce and TV wall", ResourceFile = "0002_weighbridge_workforce_tvwall.sql" },
            new Definition { Version = 3, Name = "Invoices, sorting and cheques", ResourceFile = "0003_invoice_sorting_cheques.sql" },
            new Definition { Version = 4, Name = "Accounting, expenses and posting", ResourceFile = "0004_accounting_posting.sql" },
            new Definition { Version = 5, Name = "Payments, immutable receipts and cost centers", ResourceFile = "0005_payments_receipts_cost_centers.sql" }
        };

        public static MigrationApplyResult ApplyPending(string databasePath, Func<int, string> backupBeforeMigration)
        {
            if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("Database path is required.");
            string fullPath = Path.GetFullPath(databasePath);
            string folder = Path.GetDirectoryName(fullPath);
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            var result = new MigrationApplyResult {
                AppliedVersions = new List<int>(),
                BackupPaths = new List<string>()
            };

            using (var connection = Open(fullPath))
            {
                ValidateAppliedScripts(connection);
                ValidateMigrationSequence(connection);
                result.PreviousVersion = GetCurrentVersion(connection);
                if (result.PreviousVersion > Definitions.Max(x => x.Version))
                    throw new InvalidOperationException("نسخه دیتابیس از این نسخه نرم‌افزار جدیدتر است؛ اجرای نسخه قدیمی‌تر متوقف شد.");
                foreach (var migration in Definitions)
                {
                    int current = GetCurrentVersion(connection);
                    if (current >= migration.Version) continue;

                    string backupPath = null;
                    if (HasUserTables(connection) && backupBeforeMigration != null)
                    {
                        backupPath = backupBeforeMigration(migration.Version);
                        if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
                            throw new InvalidOperationException("Migration " + migration.Version + " متوقف شد؛ نسخه پشتیبان معتبر ساخته نشد.");
                        result.BackupPaths.Add(backupPath);
                    }

                    string script = ReadEmbeddedScript(migration.ResourceFile);
                    string hash = HashText(script);
                    using (var transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            using (var command = new SQLiteCommand(script, connection, transaction))
                            {
                                command.CommandTimeout = 120;
                                command.ExecuteNonQuery();
                            }

                            if (!TableExists(connection, transaction, "SchemaMigrations"))
                                throw new InvalidOperationException("Migration must create SchemaMigrations.");
                            EnsureScriptHashColumn(connection, transaction);

                            using (var command = new SQLiteCommand(@"INSERT INTO SchemaMigrations(Version,Name,AppliedAt,ScriptSha256)
VALUES(@v,@n,@t,@h)", connection, transaction))
                            {
                                command.Parameters.AddWithValue("@v", migration.Version);
                                command.Parameters.AddWithValue("@n", migration.Name);
                                command.Parameters.AddWithValue("@t", DateTime.UtcNow.ToString("o"));
                                command.Parameters.AddWithValue("@h", hash);
                                command.ExecuteNonQuery();
                            }

                            ValidateForeignKeys(connection, transaction);
                            transaction.Commit();
                            result.AppliedVersions.Add(migration.Version);
                        }
                        catch (Exception ex)
                        {
                            try { transaction.Rollback(); } catch { }
                            string backupText = string.IsNullOrWhiteSpace(backupPath) ? "" : " Backup: " + backupPath;
                            throw new InvalidOperationException(
                                "Migration " + migration.Version + " (" + migration.Name + ") اجرا نشد؛ تراکنش کامل Rollback شد." + backupText,
                                ex);
                        }
                    }
                }
                result.CurrentVersion = GetCurrentVersion(connection);
            }
            return result;
        }

        public static int GetCurrentVersion(string databasePath)
        {
            if (!File.Exists(databasePath)) return 0;
            using (var connection = Open(Path.GetFullPath(databasePath)))
                return GetCurrentVersion(connection);
        }

        public static IList<AppliedMigration> GetAppliedMigrations(string databasePath)
        {
            var rows = new List<AppliedMigration>();
            if (!File.Exists(databasePath)) return rows;
            using (var connection = Open(Path.GetFullPath(databasePath)))
            {
                if (!TableExists(connection, null, "SchemaMigrations")) return rows;
                bool hasHash = ColumnExists(connection, null, "SchemaMigrations", "ScriptSha256");
                string sql = hasHash
                    ? "SELECT Version,Name,AppliedAt,ScriptSha256 FROM SchemaMigrations ORDER BY Version"
                    : "SELECT Version,Name,AppliedAt,'' FROM SchemaMigrations ORDER BY Version";
                using (var command = new SQLiteCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        rows.Add(new AppliedMigration {
                            Version = reader.GetInt32(0),
                            Name = reader.GetString(1),
                            AppliedAt = reader.GetString(2),
                            ScriptSha256 = reader.IsDBNull(3) ? "" : reader.GetString(3)
                        });
            }
            return rows;
        }

        /// <summary>
        /// Restores the pre-migration snapshot for the current schema version.
        /// The marker prevents this newer binary from immediately re-applying the migration.
        /// Start the matching previous application build before clearing the marker.
        /// </summary>
        public static string RollbackLastMigration(string databasePath)
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("Rollback پایگاه داده فقط برای مدیر اصلی مجاز است.");
            string fullPath = Path.GetFullPath(databasePath);
            if (!string.Equals(fullPath, Path.GetFullPath(Database.DatabasePath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Rollback فقط برای دیتابیس فعال برنامه مجاز است.");

            string backupFolder = Path.Combine(Path.GetDirectoryName(fullPath), "MigrationBackups");
            return RollbackLastMigrationCore(fullPath, backupFolder, () => BackupService.CreateBackup().FilePath);
        }

        internal static string RollbackLastMigrationForTests(string databasePath, string backupFolder, Func<string> createSafetyBackup)
        {
            if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("Database path is required.");
            if (string.IsNullOrWhiteSpace(backupFolder)) throw new ArgumentException("Migration backup folder is required.");
            if (createSafetyBackup == null) throw new ArgumentNullException(nameof(createSafetyBackup));
            return RollbackLastMigrationCore(Path.GetFullPath(databasePath), Path.GetFullPath(backupFolder), createSafetyBackup);
        }

        private static string RollbackLastMigrationCore(string fullPath, string backupFolder, Func<string> createSafetyBackup)
        {
            int current = GetCurrentVersion(fullPath);
            if (current <= 1) throw new InvalidOperationException("برای نسخه فعلی، Migration قبلی قابل Rollback وجود ندارد.");

            string pattern = "pre_migration_v" + current.ToString("D4") + "_*.db";
            string candidate = Directory.Exists(backupFolder)
                ? Directory.GetFiles(backupFolder, pattern).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
                : null;
            if (string.IsNullOrWhiteSpace(candidate)) throw new FileNotFoundException("Backup پیش از Migration فعلی پیدا نشد.");

            string hashPath = candidate + ".sha256";
            if (!File.Exists(hashPath)) throw new InvalidDataException("فایل Hash پشتیبان موجود نیست.");
            string expectedHash = File.ReadAllText(hashPath).Trim();
            if (!string.Equals(expectedHash, BackupService.ComputeSha256(candidate), StringComparison.OrdinalIgnoreCase) ||
                !BackupService.VerifyDatabase(candidate))
                throw new InvalidDataException("پشتیبان پیش از Migration از نظر Hash یا SQLite integrity معتبر نیست.");
            if (GetCurrentVersion(candidate) != current - 1)
                throw new InvalidDataException("نسخه Schema پشتیبان با یک مرحله قبل از Migration جاری مطابقت ندارد.");

            string safetyBackup = createSafetyBackup();
            if (string.IsNullOrWhiteSpace(safetyBackup) || !File.Exists(safetyBackup) || !BackupService.VerifyDatabase(safetyBackup))
                throw new InvalidOperationException("پیش از Rollback، Backup ایمنی معتبر ساخته نشد.");

            string temp = fullPath + ".rollback.tmp";
            try
            {
                File.Copy(candidate, temp, true);
                if (!BackupService.VerifyDatabase(temp)) throw new InvalidDataException("نسخه موقت Rollback سالم نیست.");
                SQLiteConnection.ClearAllPools();
                DeleteSidecar(fullPath + "-wal");
                DeleteSidecar(fullPath + "-shm");
                if (File.Exists(fullPath)) File.Replace(temp, fullPath, null);
                else File.Move(temp, fullPath);
                File.WriteAllText(fullPath + ".rollback-required",
                    "Database rolled back from schema " + current + " to " + (current - 1) +
                    ". Run the matching previous application build. Remove this marker only after compatibility review.",
                    Encoding.UTF8);
                return safetyBackup;
            }
            finally
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            }
        }

        private static void ValidateMigrationSequence(SQLiteConnection connection)
        {
            if (!TableExists(connection, null, "SchemaMigrations")) return;
            var versions = new List<int>();
            using (var command = new SQLiteCommand("SELECT Version FROM SchemaMigrations ORDER BY Version", connection))
            using (var reader = command.ExecuteReader())
                while (reader.Read()) versions.Add(reader.GetInt32(0));
            for (int i = 0; i < versions.Count; i++)
                if (versions[i] != i + 1)
                    throw new InvalidDataException("تاریخچه Migration پیوسته نیست؛ نسخه " + (i + 1) + " مورد انتظار بود.");
        }

        private static void ValidateAppliedScripts(SQLiteConnection connection)
        {
            if (!TableExists(connection, null, "SchemaMigrations") ||
                !ColumnExists(connection, null, "SchemaMigrations", "ScriptSha256")) return;

            foreach (var migration in Definitions)
            {
                string appliedHash = null;
                using (var command = new SQLiteCommand(
                    "SELECT ScriptSha256 FROM SchemaMigrations WHERE Version=@v", connection))
                {
                    command.Parameters.AddWithValue("@v", migration.Version);
                    var value = command.ExecuteScalar();
                    if (value != null && value != DBNull.Value)
                        appliedHash = Convert.ToString(value);
                }
                if (string.IsNullOrWhiteSpace(appliedHash)) continue;
                string currentHash = HashText(ReadEmbeddedScript(migration.ResourceFile));
                if (!string.Equals(appliedHash, currentHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "Migration " + migration.Version + " اسکریپت متفاوتی نسبت به نسخه اعمال‌شده دارد. اسکریپت منتشرشده را تغییر ندهید؛ Migration جدید بسازید.");
            }
        }

        private static SQLiteConnection Open(string path)
        {
            var connection = new SQLiteConnection("Data Source=" + path + ";Version=3;Pooling=False;");
            connection.Open();
            using (var command = new SQLiteCommand("PRAGMA foreign_keys=ON; PRAGMA busy_timeout=10000;", connection))
                command.ExecuteNonQuery();
            return connection;
        }

        private static bool HasUserTables(SQLiteConnection connection)
        {
            using (var command = new SQLiteCommand(@"SELECT COUNT(*) FROM sqlite_master
WHERE type='table' AND name NOT LIKE 'sqlite_%'", connection))
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

        private static int GetCurrentVersion(SQLiteConnection connection)
        {
            if (!TableExists(connection, null, "SchemaMigrations")) return 0;
            using (var command = new SQLiteCommand("SELECT COALESCE(MAX(Version),0) FROM SchemaMigrations", connection))
                return Convert.ToInt32(command.ExecuteScalar());
        }

        private static bool TableExists(SQLiteConnection connection, SQLiteTransaction transaction, string table)
        {
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@n", connection, transaction))
            {
                command.Parameters.AddWithValue("@n", table);
                return Convert.ToInt32(command.ExecuteScalar()) == 1;
            }
        }

        private static bool ColumnExists(SQLiteConnection connection, SQLiteTransaction transaction, string table, string column)
        {
            using (var command = new SQLiteCommand("PRAGMA table_info('" + table.Replace("'", "''") + "')", connection, transaction))
            using (var reader = command.ExecuteReader())
                while (reader.Read())
                    if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void EnsureScriptHashColumn(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            if (!ColumnExists(connection, transaction, "SchemaMigrations", "ScriptSha256"))
            {
                using (var command = new SQLiteCommand("ALTER TABLE SchemaMigrations ADD COLUMN ScriptSha256 TEXT NOT NULL DEFAULT ''", connection, transaction))
                    command.ExecuteNonQuery();
            }
        }

        private static void ValidateForeignKeys(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            using (var command = new SQLiteCommand("PRAGMA foreign_key_check", connection, transaction))
            using (var reader = command.ExecuteReader())
                if (reader.Read())
                    throw new InvalidDataException("Foreign key violation detected in table " + reader.GetString(0) + ".");
        }

        private static string ReadEmbeddedScript(string fileName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            string resource = assembly.GetManifestResourceNames()
                .FirstOrDefault(x => x.EndsWith(".Migrations." + fileName, StringComparison.OrdinalIgnoreCase))
                ?? assembly.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
            if (resource == null) throw new FileNotFoundException("Embedded migration not found: " + fileName);
            using (var stream = assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string HashText(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }

        private static void DeleteSidecar(string path)
        {
            if (File.Exists(path)) try { File.Delete(path); } catch { }
        }
    }
}