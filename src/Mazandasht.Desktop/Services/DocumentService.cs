using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class PendingDocumentRow
    {
        public int Id { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentType { get; set; }
        public string DocumentDate { get; set; }
        public string PartyName { get; set; }
        public long AmountRial { get; set; }
        public string Status { get; set; }
    }

    /// <summary>Creates review documents and applies the manager approval gate. Posting ledgers are implemented by domain modules.</summary>
    public static class DocumentService
    {
        private static long NextSequence(SQLiteConnection c, SQLiteTransaction tx, string key)
        {
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
        }

        public static int CreateReviewDocument(string type, DateTime documentDate, int? partyId, long amountRial, string notes)
        {
            if (string.IsNullOrWhiteSpace(type)) throw new ArgumentException("نوع سند الزامی است.");
            if (amountRial < 0) throw new ArgumentOutOfRangeException(nameof(amountRial));
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                int year = new PersianCalendar().GetYear(documentDate);
                string seqKey = "DOC:" + type.ToUpperInvariant() + ":" + year.ToString(CultureInfo.InvariantCulture);
                long sequence = NextSequence(c, tx, seqKey);
                string number = type.ToUpperInvariant() + "-" + year.ToString(CultureInfo.InvariantCulture) + "-" + sequence.ToString("D6", CultureInfo.InvariantCulture);
                using (var cmd = new SQLiteCommand(@"INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'REVIEW',@party,@amount,@notes,@user,@created,@key)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@no", number);
                    cmd.Parameters.AddWithValue("@type", type.Trim().ToUpperInvariant());
                    cmd.Parameters.AddWithValue("@date", documentDate.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@party", partyId.HasValue ? (object)partyId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@amount", amountRial);
                    cmd.Parameters.AddWithValue("@notes", notes ?? "");
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                    cmd.ExecuteNonQuery();
                }
                int id;
                using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                    id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                WriteAudit(c, tx, "CREATE_REVIEW", "Document", id.ToString(CultureInfo.InvariantCulture), notes);
                tx.Commit();
                return id;
            }
        }

        public static void Approve(int documentId)
        {
            bool manager = Session.Role == "ADMIN" || Session.Role == "MANAGER";
            DocumentWorkflow.Approve(DocumentStatus.Review, manager);
            using (var c = Database.Open()) using (var tx = c.BeginTransaction())
            {
                PaymentAllocationService.ValidatePaymentForApproval(c, tx, documentId);
                using (var cmd = new SQLiteCommand(@"UPDATE Documents SET Status='APPROVED',ApprovedBy=@u,ApprovedAt=@t
WHERE Id=@id AND Status='REVIEW'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سند در وضعیت بررسی نیست یا وجود ندارد.");
                }
                using (var operation = new SQLiteCommand(
                    "UPDATE WeighbridgeOperations SET Status='APPROVED',UpdatedAt=@t,UpdatedBy=@u WHERE SourceDocumentId=@id AND Status='REVIEW'", c, tx))
                {
                    operation.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    operation.Parameters.AddWithValue("@u", Session.UserId);
                    operation.Parameters.AddWithValue("@id", documentId);
                    operation.ExecuteNonQuery();
                }
                WriteAudit(c, tx, "APPROVE", "Document", documentId.ToString(CultureInfo.InvariantCulture), "Manager approval");
                tx.Commit();
            }
        }

        public static List<PendingDocumentRow> GetPending()
        {
            var rows = new List<PendingDocumentRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT d.Id,d.DocumentNo,d.DocumentType,d.DocumentDate,COALESCE(p.Name,''),d.AmountRial,d.Status
FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId WHERE d.Status='REVIEW' ORDER BY d.CreatedAt", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new PendingDocumentRow { Id=r.GetInt32(0), DocumentNo=r.GetString(1),
                    DocumentType=r.GetString(2), DocumentDate=DateFormattingService.ToPersianDateTime(r.GetString(3)), PartyName=r.GetString(4),
                    AmountRial=r.GetInt64(5), Status=r.GetString(6) });
            return rows;
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, string action, string entity, string id, string details)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,@e,@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId);
                cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@e", entity);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", details ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}
