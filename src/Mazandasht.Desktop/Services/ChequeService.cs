using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class ChequeRegisterRow
    {
        public int Id { get; set; }
        public string Direction { get; set; }
        public string DirectionLabel { get; set; }
        public string ChequeNumber { get; set; }
        public string SayadId { get; set; }
        public string BankName { get; set; }
        public string PartyName { get; set; }
        public long AmountRial { get; set; }
        public string IssueDate { get; set; }
        public string DueDate { get; set; }
        public string Status { get; set; }
        public string StatusLabel { get; set; }
        public string ReceiptNo { get; set; }
    }

    public static class ChequeService
    {
        public static List<ChequeRegisterRow> GetRegister(string direction = null, string status = null)
        {
            EnsureManager();
            var rows = new List<ChequeRegisterRow>();
            string sql = @"SELECT ch.Id,ch.Direction,ch.ChequeNumber,COALESCE(ch.SayadId,''),b.Name,p.Name,
ch.AmountRial,ch.IssueDate,ch.DueDate,ch.Status,COALESCE(pr.ReceiptNo,'')
FROM Cheques ch JOIN Banks b ON b.Id=ch.BankId JOIN Parties p ON p.Id=ch.PartyId
LEFT JOIN PaymentReceipts pr ON pr.DocumentId=ch.PaymentReceiptDocumentId
WHERE (@direction IS NULL OR ch.Direction=@direction) AND (@status IS NULL OR ch.Status=@status)
ORDER BY ch.DueDate,ch.Id";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@direction", string.IsNullOrWhiteSpace(direction) ? (object)DBNull.Value : direction.Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@status", string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status.Trim().ToUpperInvariant());
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        rows.Add(new ChequeRegisterRow
                        {
                            Id = r.GetInt32(0), Direction = r.GetString(1),
                            DirectionLabel = r.GetString(1) == "PAYABLE" ? "پرداختنی" : "دریافتنی",
                            ChequeNumber = r.GetString(2), SayadId = r.GetString(3),
                            BankName = r.GetString(4), PartyName = r.GetString(5),
                            AmountRial = r.GetInt64(6),
                            IssueDate = DateFormattingService.ToPersianDateTime(r.GetString(7)),
                            DueDate = DateFormattingService.ToPersianDateTime(r.GetString(8)),
                            Status = r.GetString(9), StatusLabel = StatusText(r.GetString(9)),
                            ReceiptNo = r.GetString(10)
                        });
            }
            return rows;
        }

        public static void MarkCleared(int chequeId, string bankReference) { Transition(chequeId, "CLEARED", "CLEAR_CHEQUE", bankReference); }
        public static void MarkBounced(int chequeId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("علت برگشت چک الزامی است.");
            Transition(chequeId, "BOUNCED", "BOUNCE_CHEQUE", reason);
        }
        public static void MarkEndorsed(int chequeId, string destinationPartyAndReason)
        {
            if (string.IsNullOrWhiteSpace(destinationPartyAndReason)) throw new ArgumentException("نام شخص مقصد و علت ظهرنویسی الزامی است.");
            Transition(chequeId, "ENDORSED", "ENDORSE_CHEQUE", destinationPartyAndReason);
        }
        public static void MarkDeposited(int chequeId, string bankReference) { Transition(chequeId, "DEPOSITED", "DEPOSIT_CHEQUE", bankReference); }

        private static void Transition(int chequeId, string target, string action, string details)
        {
            if (chequeId <= 0) throw new ArgumentOutOfRangeException(nameof(chequeId));
            EnsureManager();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int? receiptDocumentId;
                string chequeNumber;
                using (var cmd = new SQLiteCommand("SELECT PaymentReceiptDocumentId,ChequeNumber FROM Cheques WHERE Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", chequeId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("چک پیدا نشد.");
                        receiptDocumentId = r.IsDBNull(0) ? (int?)null : r.GetInt32(0);
                        chequeNumber = r.GetString(1);
                    }
                }
                string current;
                using (var cmd = new SQLiteCommand("SELECT Status FROM Cheques WHERE Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", chequeId);
                    current = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                if (!ChequeStateMachine.IsAllowedTransition(current, target))
                    throw new InvalidOperationException("تغییر وضعیت چک از " + current + " به " + target + " مجاز نیست.");
                using (var cmd = new SQLiteCommand("UPDATE Cheques SET Status=@status,Notes=COALESCE(Notes,'') || @append WHERE Id=@id AND Status=@current", c, tx))
                {
                    cmd.Parameters.AddWithValue("@status", target);
                    cmd.Parameters.AddWithValue("@append", string.IsNullOrWhiteSpace(details) ? "" : Environment.NewLine + action + ": " + details.Trim());
                    cmd.Parameters.AddWithValue("@id", chequeId);
                    cmd.Parameters.AddWithValue("@current", current);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("وضعیت چک هم‌زمان تغییر کرده است؛ فهرست را تازه‌سازی کنید.");
                }
                if (target == "BOUNCED" && receiptDocumentId.HasValue)
                {
                    string reason = "چک " + chequeNumber + " برگشت خورده است: " + (details ?? "");
                    using (var cmd = new SQLiteCommand(@"UPDATE SettlementReceipts
SET Status='VOID',VoidedAt=@t,VoidedBy=@u,VoidReason=@reason
WHERE Status='ACTIVE' AND ReceiptType='FULL'
AND InvoiceDocumentId IN (SELECT InvoiceDocumentId FROM PaymentReceiptAllocations
WHERE ReceiptDocumentId=@receipt AND Status='ACTIVE')", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@u", Session.UserId);
                        cmd.Parameters.AddWithValue("@reason", reason);
                        cmd.Parameters.AddWithValue("@receipt", receiptDocumentId.Value);
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'Cheque',@id,@t,@d)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@a", action);
                    cmd.Parameters.AddWithValue("@id", chequeId.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@d", "From=" + current + "; To=" + target + "; " + (details ?? ""));
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private static void EnsureManager()
        {
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربر معتبر نیست.");
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("دفتر چک و تغییر وضعیت چک فقط برای مدیر مجاز است.");
        }
        private static string StatusText(string value)
        {
            switch (value)
            {
                case "DRAFT": return "پیش‌نویس";
                case "ISSUED": return "صادرشده";
                case "RECEIVED": return "دریافت‌شده";
                case "DEPOSITED": return "واگذار‌شده";
                case "ENDORSED": return "ظهرنویسی‌شده";
                case "CLEARED": return "پاس‌شده";
                case "BOUNCED": return "برگشتی";
                default: return value;
            }
        }
    }
}