using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Aggregated, approved-only performance metrics for a barforosh.</summary>
    public sealed class SellerPerformanceRow
    {
        public int PartyId { get; set; }
        public string PartyCode { get; set; }
        public string PartyName { get; set; }
        public int InvoiceCount { get; set; }
        public decimal AllocatedWeightKg { get; set; }
        public decimal SaleableWeightKg { get; set; }
        public long GrossSalesRial { get; set; }
        public long CommissionRial { get; set; }
        public long FreightRial { get; set; }
        public long OtherDeductionsRial { get; set; }
        public long SystemNetRial { get; set; }
        public long DeclaredNetRial { get; set; }
        public long VarianceRial { get; set; }
        public long AbsoluteVarianceRial { get; set; }
        public int VarianceCount { get; set; }
        public int WarningCount { get; set; }
        public long OpenBalanceRial { get; set; }
        public int OpenInvoiceCount { get; set; }
        public long PendingReceiptRial { get; set; }
        public long ChequesPendingClearanceRial { get; set; }
        public decimal AverageSaleRateRialPerKg
        {
            get { return SaleableWeightKg <= 0m ? 0m : GrossSalesRial / SaleableWeightKg; }
        }
    }

    /// <summary>
    /// Read-only analytics. Only approved sales invoices are counted as performance;
    /// drafts and review documents remain visible in operational queues, not in KPIs.
    /// </summary>
    public static class SellerPerformanceService
    {
        public static IList<SellerPerformanceRow> GetPerformance(DateTime fromDate, DateTime toDate)
        {
            if (fromDate.Date > toDate.Date) throw new ArgumentException("تاریخ شروع نباید بعد از تاریخ پایان باشد.");
            const string sql = @"
WITH LineAgg AS (
 SELECT InvoiceDocumentId,
        SUM(CAST(AllocatedWeightKg AS REAL)) AS AllocatedWeightKg,
        SUM(CAST(SaleableWeightKg AS REAL)) AS SaleableWeightKg
 FROM SalesInvoiceLines
 GROUP BY InvoiceDocumentId
),
PayAgg AS (
 SELECT a.InvoiceDocumentId,
        SUM(CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
                  AND (pr.PaymentMethod NOT IN ('ISSUED_CHEQUE','RECEIVED_CHEQUE')
                       OR ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED','CLEARED'))
                 THEN a.AllocatedAmountRial ELSE 0 END) AS PaidRial,
        SUM(CASE WHEN pr.Status<>'APPROVED' OR d.Status<>'APPROVED'
                 THEN a.AllocatedAmountRial ELSE 0 END) AS PendingRial,
        SUM(CASE WHEN pr.Status='APPROVED' AND d.Status='APPROVED'
                  AND pr.PaymentMethod='ISSUED_CHEQUE'
                  AND ch.Status IN ('ISSUED','RECEIVED','ENDORSED','DEPOSITED')
                 THEN a.AllocatedAmountRial ELSE 0 END) AS PendingChequeRial
 FROM PaymentReceiptAllocations a
 JOIN PaymentReceipts pr ON pr.DocumentId=a.ReceiptDocumentId
 JOIN Documents d ON d.Id=pr.DocumentId
 LEFT JOIN Cheques ch ON ch.Id=pr.ChequeId
 WHERE a.Status='ACTIVE'
 GROUP BY a.InvoiceDocumentId
),
InvoiceRows AS (
 SELECT si.DocumentId,si.PartyId,si.GrossSalesRial,si.CommissionRial,si.FreightRial,
        si.OtherDeductionsRial,si.SystemNetRial,COALESCE(si.SellerDeclaredNetRial,0) AS DeclaredNetRial,
        COALESCE(si.VarianceRial,0) AS VarianceRial,
        CASE WHEN si.VarianceRial IS NOT NULL AND si.VarianceRial<>0 AND (
          (si.VarianceThresholdRial IS NULL AND si.VarianceThresholdPercent IS NULL)
          OR (si.VarianceThresholdRial IS NOT NULL AND ABS(si.VarianceRial)>si.VarianceThresholdRial)
          OR (si.VarianceThresholdPercent IS NOT NULL
              AND (ABS(CAST(si.VarianceRial AS REAL)) /
                   CASE WHEN ABS(CAST(si.SystemNetRial AS REAL))>0 THEN ABS(CAST(si.SystemNetRial AS REAL)) ELSE 1 END * 100)
                  > CAST(si.VarianceThresholdPercent AS REAL))
        ) THEN 1 ELSE 0 END AS IsWarning,
        COALESCE(la.AllocatedWeightKg,0) AS AllocatedWeightKg,
        COALESCE(la.SaleableWeightKg,0) AS SaleableWeightKg,
        CASE WHEN si.FinalNetRial-COALESCE(pa.PaidRial,0)>0
             THEN si.FinalNetRial-COALESCE(pa.PaidRial,0) ELSE 0 END AS OpenBalanceRial,
        CASE WHEN si.FinalNetRial-COALESCE(pa.PaidRial,0)>0 THEN 1 ELSE 0 END AS IsOpen,
        COALESCE(pa.PendingRial,0) AS PendingReceiptRial,
        COALESCE(pa.PendingChequeRial,0) AS PendingChequeRial,
        d.DocumentDate
 FROM SalesInvoices si
 JOIN Documents d ON d.Id=si.DocumentId
 LEFT JOIN LineAgg la ON la.InvoiceDocumentId=si.DocumentId
 LEFT JOIN PayAgg pa ON pa.InvoiceDocumentId=si.DocumentId
 WHERE si.Status='APPROVED' AND d.Status='APPROVED'
   AND d.DocumentDate>=@fromDate AND d.DocumentDate<@toDateExclusive
)
SELECT p.Id AS PartyId,p.Code AS PartyCode,p.Name AS PartyName,
       COUNT(*) AS InvoiceCount,
       SUM(ir.AllocatedWeightKg) AS AllocatedWeightKg,
       SUM(ir.SaleableWeightKg) AS SaleableWeightKg,
       SUM(ir.GrossSalesRial) AS GrossSalesRial,
       SUM(ir.CommissionRial) AS CommissionRial,
       SUM(ir.FreightRial) AS FreightRial,
       SUM(ir.OtherDeductionsRial) AS OtherDeductionsRial,
       SUM(ir.SystemNetRial) AS SystemNetRial,
       SUM(ir.DeclaredNetRial) AS DeclaredNetRial,
       SUM(ir.VarianceRial) AS VarianceRial,
       SUM(ABS(ir.VarianceRial)) AS AbsoluteVarianceRial,
       SUM(CASE WHEN ir.VarianceRial<>0 THEN 1 ELSE 0 END) AS VarianceCount,
       SUM(ir.IsWarning) AS WarningCount,
       SUM(ir.OpenBalanceRial) AS OpenBalanceRial,
       SUM(ir.IsOpen) AS OpenInvoiceCount,
       SUM(ir.PendingReceiptRial) AS PendingReceiptRial,
       SUM(ir.PendingChequeRial) AS PendingChequeRial
FROM InvoiceRows ir
JOIN Parties p ON p.Id=ir.PartyId
GROUP BY p.Id,p.Code,p.Name
ORDER BY ABS(SUM(ir.VarianceRial)) DESC, SUM(ir.GrossSalesRial) DESC;";
            var rows = new List<SellerPerformanceRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@fromDate", fromDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@toDateExclusive", toDate.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        rows.Add(new SellerPerformanceRow
                        {
                            PartyId = Convert.ToInt32(r["PartyId"], CultureInfo.InvariantCulture),
                            PartyCode = Convert.ToString(r["PartyCode"], CultureInfo.InvariantCulture),
                            PartyName = Convert.ToString(r["PartyName"], CultureInfo.InvariantCulture),
                            InvoiceCount = Convert.ToInt32(r["InvoiceCount"], CultureInfo.InvariantCulture),
                            AllocatedWeightKg = Convert.ToDecimal(r["AllocatedWeightKg"], CultureInfo.InvariantCulture),
                            SaleableWeightKg = Convert.ToDecimal(r["SaleableWeightKg"], CultureInfo.InvariantCulture),
                            GrossSalesRial = Convert.ToInt64(r["GrossSalesRial"], CultureInfo.InvariantCulture),
                            CommissionRial = Convert.ToInt64(r["CommissionRial"], CultureInfo.InvariantCulture),
                            FreightRial = Convert.ToInt64(r["FreightRial"], CultureInfo.InvariantCulture),
                            OtherDeductionsRial = Convert.ToInt64(r["OtherDeductionsRial"], CultureInfo.InvariantCulture),
                            SystemNetRial = Convert.ToInt64(r["SystemNetRial"], CultureInfo.InvariantCulture),
                            DeclaredNetRial = Convert.ToInt64(r["DeclaredNetRial"], CultureInfo.InvariantCulture),
                            VarianceRial = Convert.ToInt64(r["VarianceRial"], CultureInfo.InvariantCulture),
                            AbsoluteVarianceRial = Convert.ToInt64(r["AbsoluteVarianceRial"], CultureInfo.InvariantCulture),
                            VarianceCount = Convert.ToInt32(r["VarianceCount"], CultureInfo.InvariantCulture),
                            WarningCount = Convert.ToInt32(r["WarningCount"], CultureInfo.InvariantCulture),
                            OpenBalanceRial = Convert.ToInt64(r["OpenBalanceRial"], CultureInfo.InvariantCulture),
                            OpenInvoiceCount = Convert.ToInt32(r["OpenInvoiceCount"], CultureInfo.InvariantCulture),
                            PendingReceiptRial = Convert.ToInt64(r["PendingReceiptRial"], CultureInfo.InvariantCulture),
                            ChequesPendingClearanceRial = Convert.ToInt64(r["PendingChequeRial"], CultureInfo.InvariantCulture)
                        });
                    }
                }
            }
            return rows;
        }
    }
}
