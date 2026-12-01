using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    /// <summary>
    /// Derived party sub-ledger based only on approved source invoices and accepted outgoing payment instruments.
    /// Positive balance means the business owes the party; negative balance means party credit/advance.
    /// </summary>
    public sealed class PartyAccountSummary
    {
        public int PartyId { get; set; }
        public string PartyCode { get; set; }
        public string PartyName { get; set; }
        public long ApprovedInvoicesRial { get; set; }
        public long ApprovedPaymentsRial { get; set; }
        public long BalanceRial { get; set; }
        public long PendingReceiptsRial { get; set; }
        public long PendingInvoicesRial { get; set; }
        public long ChequesPendingClearanceRial { get; set; }
    }

    public sealed class PartyAccountEntry
    {
        public int DocumentId { get; set; }
        public string DocumentDate { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentType { get; set; }
        public long AmountRial { get; set; }
        public long SignedAmountRial { get; set; }
        public long BalanceAfterRial { get; set; }
        public string Status { get; set; }
        public bool AffectsBalance { get; set; }
        public string EffectLabel { get; set; }
    }

    /// <summary>
    /// Builds a traceable party balance from approved invoices and approved outgoing receipts.
    /// No duplicated mutable balance is stored, so a failed update cannot desynchronise the account.
    /// </summary>
    public static class PartyAccountService
    {
        private const string AcceptedChequeStatuses = "'ISSUED','RECEIVED','ENDORSED','DEPOSITED','CLEARED'";

        public static PartyAccountSummary GetSummary(int partyId)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            using (var c = Database.Open())
            {
                string code;
                string name;
                using (var cmd = new SQLiteCommand("SELECT Code,Name FROM Parties WHERE Id=@id", c))
                {
                    cmd.Parameters.AddWithValue("@id", partyId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("طرف‌حساب پیدا نشد.");
                        code = r.GetString(0);
                        name = r.GetString(1);
                    }
                }

                const string sql = @"
SELECT
 COALESCE((SELECT SUM(FinalAmountRial) FROM PurchaseInvoices WHERE PartyId=@id AND Status='APPROVED'),0)
 + COALESCE((SELECT SUM(FinalNetRial) FROM SalesInvoices WHERE PartyId=@id AND Status='APPROVED'),0) AS InvoicesRial,
 COALESCE((SELECT SUM(FinalAmountRial) FROM PurchaseInvoices WHERE PartyId=@id AND Status IN ('DRAFT','REVIEW')),0)
 + COALESCE((SELECT SUM(FinalNetRial) FROM SalesInvoices WHERE PartyId=@id AND Status IN ('DRAFT','REVIEW')),0) AS PendingInvoicesRial,
 COALESCE((SELECT SUM(pr.AmountRial)
   FROM PaymentReceipts pr JOIN Documents d ON d.Id=pr.DocumentId
   LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
   WHERE pr.PartyId=@id AND pr.Direction='OUTGOING' AND pr.Status='APPROVED' AND d.Status='APPROVED'
   AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE') OR ch.Status IN (" + AcceptedChequeStatuses + @"))),0) AS PaymentsRial,
 COALESCE((SELECT SUM(pr.AmountRial)
   FROM PaymentReceipts pr JOIN Documents d ON d.Id=pr.DocumentId
   WHERE pr.PartyId=@id AND pr.Direction='OUTGOING' AND (pr.Status<>'APPROVED' OR d.Status<>'APPROVED') AND d.Status<>'VOID'),0) AS PendingRial,
 COALESCE((SELECT SUM(pr.AmountRial)
   FROM PaymentReceipts pr JOIN Documents d ON d.Id=pr.DocumentId
   JOIN Cheques ch ON ch.Id=pr.ChequeId
   WHERE pr.PartyId=@id AND pr.Direction='OUTGOING' AND pr.Status='APPROVED' AND d.Status='APPROVED'
   AND pr.PaymentMethod='ISSUED_CHEQUE' AND ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED')),0) AS PendingChequeRial;";
                using (var cmd = new SQLiteCommand(sql, c))
                {
                    cmd.Parameters.AddWithValue("@id", partyId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) throw new InvalidOperationException("محاسبه مانده حساب طرف‌حساب ناموفق بود.");
                        var invoices = Convert.ToInt64(r["InvoicesRial"], CultureInfo.InvariantCulture);
                        var payments = Convert.ToInt64(r["PaymentsRial"], CultureInfo.InvariantCulture);
                        return new PartyAccountSummary
                        {
                            PartyId = partyId,
                            PartyCode = code,
                            PartyName = name,
                            ApprovedInvoicesRial = invoices,
                            ApprovedPaymentsRial = payments,
                            BalanceRial = checked(invoices - payments),
                            PendingReceiptsRial = Convert.ToInt64(r["PendingRial"], CultureInfo.InvariantCulture),
                            PendingInvoicesRial = Convert.ToInt64(r["PendingInvoicesRial"], CultureInfo.InvariantCulture),
                            ChequesPendingClearanceRial = Convert.ToInt64(r["PendingChequeRial"], CultureInfo.InvariantCulture)
                        };
                    }
                }
            }
        }

        public static IList<PartyAccountEntry> GetEntries(int partyId)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            const string sql = @"
SELECT x.DocumentId,x.DocumentDate,x.DocumentNo,x.DocumentType,x.AmountRial,x.Status,
       x.Sign,x.IsEffective,x.Detail
FROM (
 SELECT pi.DocumentId,pi.InvoiceDate AS DocumentDate,pi.InvoiceNo AS DocumentNo,
        'فاکتور خرید' AS DocumentType,pi.FinalAmountRial AS AmountRial,pi.Status,1 AS Sign,
        CASE WHEN pi.Status='APPROVED' THEN 1 ELSE 0 END AS IsEffective,
        COALESCE(pi.Notes,'') AS Detail
 FROM PurchaseInvoices pi WHERE pi.PartyId=@id
 UNION ALL
 SELECT si.DocumentId,d.DocumentDate,si.InvoiceNo,'فاکتور فروش بارفروش',si.FinalNetRial,si.Status,1,
        CASE WHEN si.Status='APPROVED' AND d.Status='APPROVED' THEN 1 ELSE 0 END,
        COALESCE(si.Notes,'') FROM SalesInvoices si JOIN Documents d ON d.Id=si.DocumentId WHERE si.PartyId=@id
 UNION ALL
 SELECT pr.DocumentId,pr.PaymentDate,pr.ReceiptNo,'پرداخت به طرف‌حساب',pr.AmountRial,
        pr.Status || CASE WHEN ch.Status IS NOT NULL THEN ' / ' || ch.Status ELSE '' END,-1,
        CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
          AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE')
               OR ch.Status IN (" + AcceptedChequeStatuses + @")) THEN 1 ELSE 0 END,
        COALESCE(pr.Notes,'') || CASE WHEN pr.PaymentMethod='ISSUED_CHEQUE' THEN ' · چک صادره' ELSE '' END
 FROM PaymentReceipts pr
 JOIN Documents d ON d.Id=pr.DocumentId
 LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
 WHERE pr.PartyId=@id AND pr.Direction='OUTGOING'
) x
ORDER BY x.DocumentDate,x.DocumentId;";
            var entries = new List<PartyAccountEntry>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@id", partyId);
                using (var r = cmd.ExecuteReader())
                {
                    long running = 0;
                    while (r.Read())
                    {
                        var amount = Convert.ToInt64(r["AmountRial"], CultureInfo.InvariantCulture);
                        var effective = Convert.ToInt32(r["IsEffective"], CultureInfo.InvariantCulture) == 1;
                        var sign = Convert.ToInt32(r["Sign"], CultureInfo.InvariantCulture);
                        if (effective) running = checked(running + (sign * amount));
                        entries.Add(new PartyAccountEntry
                        {
                            DocumentId = Convert.ToInt32(r["DocumentId"], CultureInfo.InvariantCulture),
                            DocumentDate = Convert.ToString(r["DocumentDate"], CultureInfo.InvariantCulture),
                            DocumentNo = Convert.ToString(r["DocumentNo"], CultureInfo.InvariantCulture),
                            DocumentType = Convert.ToString(r["DocumentType"], CultureInfo.InvariantCulture),
                            AmountRial = amount,
                            SignedAmountRial = effective ? sign * amount : 0L,
                            BalanceAfterRial = running,
                            Status = Convert.ToString(r["Status"], CultureInfo.InvariantCulture),
                            AffectsBalance = effective,
                            EffectLabel = !effective ? "در انتظار تأیید/وصول" : sign > 0 ? "افزایش بدهی" : "کاهش بدهی"
                        });
                    }
                }
            }
            return entries;
        }
    }
}
