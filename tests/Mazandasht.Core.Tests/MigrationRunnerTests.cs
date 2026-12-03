using System;
using System.IO;
using System.Linq;
using Mazandasht.Desktop.Services;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class MigrationRunnerTests
    {
        private string _folder;
        private string _databasePath;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MindMazan_MigrationTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _databasePath = Path.Combine(_folder, "test.db");
        }

        [TearDown]
        public void TearDown()
        {
            try { System.Data.SQLite.SQLiteConnection.ClearAllPools(); } catch { }
            try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); } catch { }
        }

        [Test]
        public void FreshDatabaseAppliesAllMigrationsAndIsIdempotent()
        {
            var first = MigrationRunner.ApplyPending(_databasePath,
                version => BackupService.CreateMigrationBackup(_databasePath, version).FilePath);

            Assert.That(first.PreviousVersion, Is.EqualTo(0));
            Assert.That(first.CurrentVersion, Is.EqualTo(5));
            Assert.That(first.AppliedVersions, Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            Assert.That(first.BackupPaths.Count, Is.EqualTo(4)); // No backup is needed for an empty database.
            Assert.That(BackupService.VerifyDatabase(_databasePath), Is.True);

            var applied = MigrationRunner.GetAppliedMigrations(_databasePath);
            Assert.That(applied.Count, Is.EqualTo(5));
            Assert.That(applied.All(x => !string.IsNullOrWhiteSpace(x.ScriptSha256)), Is.True);

            var second = MigrationRunner.ApplyPending(_databasePath,
                version => throw new AssertionException("A completed migration must not run again."));
            Assert.That(second.AppliedVersions.Count, Is.EqualTo(0));
            Assert.That(second.CurrentVersion, Is.EqualTo(5));
        }

        [Test]
        public void RollbackRestoresPreviousSchemaAndCreatesVerifiedSafetyBackup()
        {
            MigrationRunner.ApplyPending(_databasePath,
                version => BackupService.CreateMigrationBackup(_databasePath, version).FilePath);
            Assert.That(MigrationRunner.GetCurrentVersion(_databasePath), Is.EqualTo(5));

            string migrationBackupFolder = Path.Combine(_folder, "MigrationBackups");
            string safetyBackup = MigrationRunner.RollbackLastMigrationForTests(
                _databasePath,
                migrationBackupFolder,
                () => BackupService.CreateMigrationBackup(_databasePath, 99).FilePath);

            Assert.That(File.Exists(safetyBackup), Is.True);
            Assert.That(BackupService.VerifyDatabase(safetyBackup), Is.True);
            Assert.That(BackupService.VerifyDatabase(_databasePath), Is.True);
            Assert.That(MigrationRunner.GetCurrentVersion(_databasePath), Is.EqualTo(4));
            Assert.That(File.Exists(_databasePath + ".rollback-required"), Is.True);
        }

        [Test]
        public void ExistingLegacyDatabaseIsBackedUpBeforeBaselineMigration()
        {
            using (var connection = new System.Data.SQLite.SQLiteConnection("Data Source=" + _databasePath + ";Version=3;"))
            {
                connection.Open();
                using (var command = new System.Data.SQLite.SQLiteCommand(
                    "CREATE TABLE LegacyMarker(Id INTEGER PRIMARY KEY, Value TEXT NOT NULL); INSERT INTO LegacyMarker(Value) VALUES('preserve-me');",
                    connection))
                    command.ExecuteNonQuery();
            }

            string firstBackup = null;
            var result = MigrationRunner.ApplyPending(_databasePath, version => {
                var backup = BackupService.CreateMigrationBackup(_databasePath, version);
                firstBackup = backup.FilePath;
                return backup.FilePath;
            });

            Assert.That(result.CurrentVersion, Is.EqualTo(5));
            Assert.That(File.Exists(firstBackup), Is.True);
            Assert.That(File.Exists(firstBackup + ".sha256"), Is.True);
            Assert.That(BackupService.VerifyDatabase(firstBackup), Is.True);
            using (var connection = new System.Data.SQLite.SQLiteConnection("Data Source=" + _databasePath + ";Version=3;"))
            {
                connection.Open();
                using (var command = new System.Data.SQLite.SQLiteCommand("SELECT Value FROM LegacyMarker WHERE Id=1", connection))
                    Assert.That(Convert.ToString(command.ExecuteScalar()), Is.EqualTo("preserve-me"));
            }
        }
    }
}