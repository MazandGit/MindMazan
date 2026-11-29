using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mazandasht.Desktop.Models;

namespace Mazandasht.Desktop.Services
{
    public sealed class NewUserResult
    {
        public int UserId { get; set; }
        public string Username { get; set; }
        public string PrivateKey { get; set; }
    }

    /// <summary>Administrator-only user provisioning and one-time private-key issuance.</summary>
    public static class UserService
    {
        private static readonly string[] AllowedRoles = { "MANAGER", "OPERATOR", "ACCOUNTANT", "WEIGHBRIDGE", "SALES", "WAREHOUSE" };

        public static List<UserRow> GetUsers()
        {
            var rows = new List<UserRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT u.Id,u.Username,u.DisplayName,u.Role,
COALESCE(k.KeyPrefix,'—'),u.IsActive
FROM AppUsers u LEFT JOIN UserKeys k ON k.UserId=u.Id AND k.RevokedAt IS NULL
ORDER BY u.Id", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new UserRow { Id=r.GetInt32(0), Username=r.GetString(1),
                    DisplayName=r.GetString(2), Role=r.GetString(3), KeyPrefix=r.GetString(4),
                    Status=r.GetInt32(5)==1?"فعال":"غیرفعال" });
            return rows;
        }

        public static NewUserResult CreateInitialAdministrator(string username, string displayName, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || username.Trim().Length < 3)
                throw new ArgumentException("نام کاربری حداقل ۳ نویسه باشد.");
            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("نام نمایشی الزامی است.");
            if (string.IsNullOrEmpty(password) || password.Length < 10) throw new ArgumentException("گذرواژه حداقل ۱۰ نویسه باشد.");
            if (Database.HasAdministrator()) throw new InvalidOperationException("مدیر اصلی قبلاً ایجاد شده است.");

            var salt = SecurityService.NewSalt();
            var passwordHash = SecurityService.HashPassword(password, salt, SecurityService.DefaultIterations);
            string key = GeneratePrivateKey();
            byte[] keyHash = HashKey(key);
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT INTO AppUsers(Username,DisplayName,Role,PasswordSalt,PasswordHash,Iterations,CreatedAt)
VALUES(@u,@d,'ADMIN',@s,@h,@i,@t)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", username.Trim());
                    cmd.Parameters.AddWithValue("@d", displayName.Trim());
                    cmd.Parameters.AddWithValue("@s", salt);
                    cmd.Parameters.AddWithValue("@h", passwordHash);
                    cmd.Parameters.AddWithValue("@i", SecurityService.DefaultIterations);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }
                int id;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                InsertKey(c, tx, id, keyHash, key.Substring(0, 8), id);
                using (var audit = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@a,'CREATE_INITIAL_ADMIN','User',@id,@t,'Initial administrator and private key issued')", c, tx))
                {
                    audit.Parameters.AddWithValue("@a", id);
                    audit.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                    audit.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    audit.ExecuteNonQuery();
                }
                tx.Commit();
                return new NewUserResult { UserId=id, Username=username.Trim(), PrivateKey=key };
            }
        }

        public static NewUserResult CreateUser(string username, string displayName, string role, string password)
        {
            EnsureAdministrator();
            if (string.IsNullOrWhiteSpace(username) || username.Trim().Length < 3)
                throw new ArgumentException("نام کاربری حداقل ۳ نویسه باشد.");
            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("نام نمایشی الزامی است.");
            role = (role ?? "").Trim().ToUpperInvariant();
            if (Array.IndexOf(AllowedRoles, role) < 0) throw new ArgumentException("نقش انتخاب‌شده مجاز نیست.");
            if (string.IsNullOrEmpty(password) || password.Length < 10) throw new ArgumentException("گذرواژه حداقل ۱۰ نویسه باشد.");

            var salt = SecurityService.NewSalt();
            var passwordHash = SecurityService.HashPassword(password, salt, SecurityService.DefaultIterations);
            string key = GeneratePrivateKey();
            byte[] keyHash = HashKey(key);
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT INTO AppUsers(Username,DisplayName,Role,PasswordSalt,PasswordHash,Iterations,CreatedAt)
VALUES(@u,@d,@r,@s,@h,@i,@t)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", username.Trim());
                    cmd.Parameters.AddWithValue("@d", displayName.Trim());
                    cmd.Parameters.AddWithValue("@r", role);
                    cmd.Parameters.AddWithValue("@s", salt);
                    cmd.Parameters.AddWithValue("@h", passwordHash);
                    cmd.Parameters.AddWithValue("@i", SecurityService.DefaultIterations);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }
                int id;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                InsertKey(c, tx, id, keyHash, key.Substring(0, 8), Session.UserId);
                WriteAudit(c, tx, "CREATE_USER", id, "Role=" + role);
                tx.Commit();
                return new NewUserResult { UserId=id, Username=username.Trim(), PrivateKey=key };
            }
        }

        public static NewUserResult RotatePrivateKey(int userId)
        {
            EnsureAdministrator();
            string key = GeneratePrivateKey();
            byte[] hash = HashKey(key);
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("UPDATE UserKeys SET RevokedAt=@t WHERE UserId=@id AND RevokedAt IS NULL", c, tx))
                { cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture)); cmd.Parameters.AddWithValue("@id", userId); cmd.ExecuteNonQuery(); }
                string username;
                using (var cmd = new SQLiteCommand("SELECT Username FROM AppUsers WHERE Id=@id AND IsActive=1", c, tx))
                { cmd.Parameters.AddWithValue("@id", userId); username = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
                if (string.IsNullOrEmpty(username)) throw new InvalidOperationException("کاربر فعال پیدا نشد.");
                InsertKey(c, tx, userId, hash, key.Substring(0, 8), Session.UserId);
                WriteAudit(c, tx, "ROTATE_PRIVATE_KEY", userId, "New key issued; previous key revoked");
                tx.Commit();
                return new NewUserResult { UserId=userId, Username=username, PrivateKey=key };
            }
        }

        public static bool VerifyPrivateKey(int userId, string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            byte[] supplied = HashKey(key.Trim());
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT KeyHash FROM UserKeys WHERE UserId=@id AND RevokedAt IS NULL", c))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    byte[] expected = (byte[])r["KeyHash"];
                    if (expected.Length != supplied.Length) return false;
                    int diff = 0;
                    for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ supplied[i];
                    return diff == 0;
                }
            }
        }

        private static void EnsureAdministrator()
        {
            if (!Session.IsAdministrator) throw new UnauthorizedAccessException("فقط Administrator می‌تواند کاربران و کلیدها را مدیریت کند.");
        }

        private static string GeneratePrivateKey()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            string token = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "MZD-" + token;
        }

        private static byte[] HashKey(string key)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes(key));
        }

        private static void InsertKey(SQLiteConnection c, SQLiteTransaction tx, int userId, byte[] hash, string prefix, int createdBy)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO UserKeys(UserId,KeyHash,KeyPrefix,CreatedAt,CreatedBy)
VALUES(@u,@h,@p,@t,@by)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", userId);
                cmd.Parameters.AddWithValue("@h", hash);
                cmd.Parameters.AddWithValue("@p", prefix);
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@by", createdBy);
                cmd.ExecuteNonQuery();
            }
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, string action, int userId, string details)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@a,@x,'User',@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@a", Session.UserId);
                cmd.Parameters.AddWithValue("@x", action);
                cmd.Parameters.AddWithValue("@id", userId.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", details ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}
