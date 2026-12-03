using System;
using System.Data.SQLite;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Local bank-account registry used by payment receipts; account data never leaves SQLite.</summary>
    public static class BankAccountService
    {
        /// <summary>Creates a bank account with optional account/card/Sheba identifiers.</summary>
        public static int Create(int bankId, string accountTitle, string accountNumber, string cardNumber, string sheba)
        {
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("تعریف حساب بانکی فقط برای مدیر مجاز است.");
            if (bankId <= 0) throw new ArgumentOutOfRangeException(nameof(bankId));
            if (string.IsNullOrWhiteSpace(accountTitle)) throw new ArgumentException("عنوان حساب بانکی الزامی است.");

            string normalizedCard = DigitsOnly(cardNumber);
            if (normalizedCard.Length > 0 && normalizedCard.Length != 16)
                throw new ArgumentException("شماره کارت در صورت ورود باید ۱۶ رقم باشد.");
            string normalizedSheba = NormalizeSheba(sheba);
            if (normalizedSheba.Length > 0 && !Regex.IsMatch(normalizedSheba, @"^IR[0-9]{24}$"))
                throw new ArgumentException("شماره شبا باید با IR و ۲۴ رقم وارد شود.");

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var check = new SQLiteCommand("SELECT COUNT(*) FROM Banks WHERE Id=@id AND IsActive=1", c, tx))
                {
                    check.Parameters.AddWithValue("@id", bankId);
                    if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                        throw new InvalidOperationException("بانک فعال پیدا نشد.");
                }

                using (var cmd = new SQLiteCommand(@"INSERT INTO BankAccounts(
BankId,AccountTitle,AccountNumber,CardNumber,Sheba,IsActive,CreatedAt,CreatedBy)
VALUES(@bank,@title,@number,@card,@sheba,1,@created,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@bank", bankId);
                    cmd.Parameters.AddWithValue("@title", accountTitle.Trim());
                    cmd.Parameters.AddWithValue("@number", accountNumber ?? "");
                    cmd.Parameters.AddWithValue("@card", normalizedCard);
                    cmd.Parameters.AddWithValue("@sheba", normalizedSheba);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.ExecuteNonQuery();
                }

                int id;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);

                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'CREATE','BankAccount',@id,@t,@d)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@d", "Bank account title=" + accountTitle.Trim() + "; identifiers are stored locally");
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return id;
            }
        }

        private static string DigitsOnly(string value)
        {
            if (value == null) return "";
            const string fa = "۰۱۲۳۴۵۶۷۸۹";
            const string ar = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                value = value.Replace(fa[i], (char)('0' + i));
                value = value.Replace(ar[i], (char)('0' + i));
            }
            return Regex.Replace(value, @"[^0-9]", "");
        }

        private static string NormalizeSheba(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string normalized = value.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();
            const string fa = "۰۱۲۳۴۵۶۷۸۹";
            const string ar = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                normalized = normalized.Replace(fa[i], (char)('0' + i));
                normalized = normalized.Replace(ar[i], (char)('0' + i));
            }
            return normalized;
        }
    }
}