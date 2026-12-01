using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class ProductAnalyticsOption
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public sealed class ProductAnalyticsGradeOption
    {
        public string Value { get; set; }
        public string Name { get; set; }
    }

    public sealed class ProductAnalyticsTicketOption
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>Aggregated product/grade performance derived from approved seller invoices.</summary>
    public sealed class ProductPerformanceRow
    {
        public string Label { get; set; }
        public DateTime? BucketDate { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public string GradeSnapshot { get; set; }
        public int InvoiceCount { get; set; }
        public int TicketCount { get; set; }
        public decimal AllocatedWeightKg { get; set; }
        public decimal SaleableWeightKg { get; set; }
        public decimal TotalLossKg { get; set; }
        public decimal LossPercent { get; set; }
        public long GrossSalesRial { get; set; }
        public long CommissionRial { get; set; }
        public long FreightRial { get; set; }
        public long OtherDeductionsRial { get; set; }
        public long SystemNetRial { get; set; }
        public decimal AverageSaleRateRialPerKg { get; set; }
        public decimal FreightRialPerKg { get; set; }
    }

    /// <summary>
    /// Product analytics read model. Invoice-level commission is allocated by line gross sales;
    /// freight is allocated by allocated weight; other deductions follow line gross sales.
    /// These are analytical allocations only and never modify source invoices or accounting entries.
    /// </summary>
    public static class ProductPerformanceService
    {
        private sealed class RawLine
        {
            public int InvoiceId;
            public int TicketId;
            public int PartyId;
            public int ProductId;
            public string InvoiceNo;
            public string ProductName;
            public string Grade;
            public string SellerName;
            public DateTime InvoiceDate;
            public decimal AllocatedWeight;
            public decimal PercentageLoss;
            public decimal AdditionalLoss;
            public decimal SaleableWeight;
            public long LineAmount;
            public long CommissionTotal;
            public long FreightTotal;
            public long OtherDeductionsTotal;
            public long SystemNetTotal;
            public long AllocatedCommission;
            public long AllocatedFreight;
            public long AllocatedOtherDeductions;
            public long AllocatedSystemNet;
        }

        public static IList<ProductAnalyticsOption> GetProductOptions()
        {
            var result = new List<ProductAnalyticsOption> { new ProductAnalyticsOption { Id = 0, Name = "همه محصولات" } };
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,Name FROM Products WHERE IsActive=1 ORDER BY Name", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    result.Add(new ProductAnalyticsOption { Id = r.GetInt32(0), Name = r.GetString(1) });
            return result;
        }

        public static IList<ProductAnalyticsOption> GetSellerOptions()
        {
            var result = new List<ProductAnalyticsOption> { new ProductAnalyticsOption { Id = 0, Name = "همه بارفروشان" } };
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT DISTINCT p.Id,p.Name
FROM Parties p JOIN SalesInvoices si ON si.PartyId=p.Id
WHERE p.IsActive=1 ORDER BY p.Name", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    result.Add(new ProductAnalyticsOption { Id = r.GetInt32(0), Name = r.GetString(1) });
            return result;
        }

        public static IList<ProductAnalyticsGradeOption> GetGradeOptions(int productId)
        {
            var result = new List<ProductAnalyticsGradeOption> { new ProductAnalyticsGradeOption { Value = "", Name = "همه درجات و سایزها" } };
            const string sql = @"SELECT DISTINCT COALESCE(sl.GradeSnapshot,'')
FROM SalesInvoiceLines sl JOIN SalesInvoices si ON si.DocumentId=sl.InvoiceDocumentId
JOIN Documents d ON d.Id=si.DocumentId
WHERE si.Status='APPROVED' AND d.Status='APPROVED'
AND (@productId=0 OR sl.ProductId=@productId)
ORDER BY COALESCE(sl.GradeSnapshot,'')";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@productId", productId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        string value = r.IsDBNull(0) ? "" : r.GetString(0);
                        result.Add(new ProductAnalyticsGradeOption
                        {
                            Value = value,
                            Name = string.IsNullOrWhiteSpace(value) ? "بدون درجه/سایز" : value
                        });
                    }
            }
            return result;
        }

        public static IList<ProductAnalyticsTicketOption> GetSourceTicketOptions(DateTime fromDate, DateTime toDate, int partyId)
        {
            var result = new List<ProductAnalyticsTicketOption> { new ProductAnalyticsTicketOption { Id = 0, Name = "تمام خروجی‌های باسکول" } };
            const string sql = @"SELECT DISTINCT wt.DocumentId,td.DocumentNo,wt.VehicleNo,p.Name
FROM SalesInvoices si
JOIN Documents idoc ON idoc.Id=si.DocumentId
JOIN WeighTickets wt ON wt.DocumentId=si.SourceOutboundWeighTicketId
JOIN Documents td ON td.Id=wt.DocumentId
JOIN Parties p ON p.Id=si.PartyId
WHERE si.Status='APPROVED' AND idoc.Status='APPROVED'
AND idoc.DocumentDate>=@fromDate AND idoc.DocumentDate<@toDateExclusive
AND (@partyId=0 OR si.PartyId=@partyId)
ORDER BY td.DocumentNo DESC";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@fromDate", fromDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@toDateExclusive", toDate.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@partyId", partyId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        string vehicle = r.IsDBNull(2) ? "" : r.GetString(2);
                        result.Add(new ProductAnalyticsTicketOption
                        {
                            Id = r.GetInt32(0),
                            Name = r.GetString(1) + (string.IsNullOrWhiteSpace(vehicle) ? "" : " • " + vehicle) + " • " + r.GetString(3)
                        });
                    }
            }
            return result;
        }

        public static IList<ProductPerformanceRow> GetProductBreakdown(
            DateTime fromDate, DateTime toDate, int productId, int partyId, int sourceTicketId, string grade)
        {
            var lines = GetAllocatedLines(fromDate, toDate, partyId, sourceTicketId)
                .Where(x => (productId <= 0 || x.ProductId == productId)
                    && (string.IsNullOrWhiteSpace(grade) || string.Equals(x.Grade, grade, StringComparison.Ordinal)))
                .ToList();

            return lines.GroupBy(x => new { x.ProductId, x.ProductName, x.Grade })
                .Select(g => BuildAggregate(g.ToList(), g.Key.ProductId, g.Key.ProductName, g.Key.Grade,
                    (g.Key.ProductName ?? "محصول") + (string.IsNullOrWhiteSpace(g.Key.Grade) ? "" : " • " + g.Key.Grade), null))
                .OrderByDescending(x => x.GrossSalesRial).ToList();
        }

        public static IList<ProductPerformanceRow> GetProductTrend(
            DateTime fromDate, DateTime toDate, int productId, int partyId, int sourceTicketId, string grade, string grouping)
        {
            if (productId <= 0) throw new ArgumentException("برای نمودار روند قیمت، یک محصول مشخص انتخاب کنید.");
            string bucketMode = string.IsNullOrWhiteSpace(grouping) || grouping == "AUTO"
                ? DashboardDateRangeResolver.GetSuggestedGrouping(fromDate, toDate) : grouping.Trim().ToUpperInvariant();
            if (bucketMode != "DAY" && bucketMode != "WEEK" && bucketMode != "MONTH")
                throw new ArgumentException("نوع گروه‌بندی زمانی معتبر نیست.");

            var lines = GetAllocatedLines(fromDate, toDate, partyId, sourceTicketId)
                .Where(x => x.ProductId == productId
                    && (string.IsNullOrWhiteSpace(grade) || string.Equals(x.Grade, grade, StringComparison.Ordinal)))
                .ToList();
            var calendar = new PersianCalendar();
            return lines.GroupBy(x => Bucket(x.InvoiceDate, bucketMode, calendar))
                .OrderBy(g => g.Key)
                .Select(g => BuildAggregate(g.ToList(), productId,
                    g.First().ProductName, string.IsNullOrWhiteSpace(grade) ? "همه درجات" : grade,
                    DashboardDateRangeResolver.FormatPersianDate(g.Key), g.Key))
                .ToList();
        }

        private static List<RawLine> GetAllocatedLines(DateTime fromDate, DateTime toDate, int partyId, int sourceTicketId)
        {
            if (fromDate.Date > toDate.Date) throw new ArgumentException("تاریخ شروع نباید بعد از تاریخ پایان باشد.");
            const string sql = @"SELECT sl.InvoiceDocumentId,si.SourceOutboundWeighTicketId,si.PartyId,
p.Name,sl.ProductId,sl.ProductNameSnapshot,COALESCE(sl.GradeSnapshot,''),
sl.AllocatedWeightKg,sl.PercentageLossKg,sl.AdditionalLossKg,sl.SaleableWeightKg,
sl.LineAmountRial,si.CommissionRial,si.FreightRial,si.OtherDeductionsRial,si.SystemNetRial,
d.DocumentDate,si.InvoiceNo
FROM SalesInvoiceLines sl
JOIN SalesInvoices si ON si.DocumentId=sl.InvoiceDocumentId
JOIN Documents d ON d.Id=si.DocumentId
JOIN Parties p ON p.Id=si.PartyId
WHERE si.Status='APPROVED' AND d.Status='APPROVED'
AND d.DocumentDate>=@fromDate AND d.DocumentDate<@toDateExclusive
AND (@partyId=0 OR si.PartyId=@partyId)
AND (@ticketId=0 OR si.SourceOutboundWeighTicketId=@ticketId)
ORDER BY d.DocumentDate,si.DocumentId,sl.SortOrder,sl.Id";
            var result = new List<RawLine>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@fromDate", fromDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@toDateExclusive", toDate.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@partyId", partyId);
                cmd.Parameters.AddWithValue("@ticketId", sourceTicketId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        DateTime date;
                        if (!DateTime.TryParse(r.GetString(17), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date))
                            continue;
                        if (date.Kind == DateTimeKind.Utc) date = date.ToLocalTime();
                        result.Add(new RawLine
                        {
                            InvoiceId = r.GetInt32(0),
                            TicketId = r.GetInt32(1),
                            PartyId = r.GetInt32(2),
                            SellerName = r.GetString(3),
                            ProductId = r.GetInt32(4),
                            ProductName = r.GetString(5),
                            Grade = r.IsDBNull(6) ? "" : r.GetString(6),
                            AllocatedWeight = ParseDecimal(r.GetString(7)),
                            PercentageLoss = ParseDecimal(r.GetString(8)),
                            AdditionalLoss = ParseDecimal(r.GetString(9)),
                            SaleableWeight = ParseDecimal(r.GetString(10)),
                            LineAmount = r.GetInt64(11),
                            CommissionTotal = r.GetInt64(12),
                            FreightTotal = r.GetInt64(13),
                            OtherDeductionsTotal = r.GetInt64(14),
                            SystemNetTotal = r.GetInt64(15),
                            InvoiceDate = date.Date,
                            InvoiceNo = r.GetString(18)
                        });
                    }
                }
            }

            foreach (var invoice in result.GroupBy(x => x.InvoiceId))
            {
                var invoiceLines = invoice.ToList();
                long gross = invoiceLines.Sum(x => x.LineAmount);
                decimal allocatedWeight = invoiceLines.Sum(x => x.AllocatedWeight);
                var commission = Allocate(invoiceLines, gross, x => x.LineAmount, invoiceLines[0].CommissionTotal);
                var freight = Allocate(invoiceLines, allocatedWeight, x => x.AllocatedWeight, invoiceLines[0].FreightTotal);
                var other = Allocate(invoiceLines, gross, x => x.LineAmount, invoiceLines[0].OtherDeductionsTotal);
                var net = Allocate(invoiceLines, gross, x => x.LineAmount, invoiceLines[0].SystemNetTotal);
                for (int i = 0; i < invoiceLines.Count; i++)
                {
                    invoiceLines[i].AllocatedCommission = commission[i];
                    invoiceLines[i].AllocatedFreight = freight[i];
                    invoiceLines[i].AllocatedOtherDeductions = other[i];
                    invoiceLines[i].AllocatedSystemNet = net[i];
                }
            }
            return result;
        }

        private static long[] Allocate(IList<RawLine> lines, long denominatorUnused, Func<RawLine, decimal> basis, long total)
        {
            decimal basisTotal = lines.Sum(basis);
            var result = new long[lines.Count];
            long remaining = total;
            for (int i = 0; i < lines.Count; i++)
            {
                if (i == lines.Count - 1)
                {
                    result[i] = remaining;
                    break;
                }
                long value = 0;
                if (basisTotal > 0m)
                    value = (long)decimal.Round((decimal)total * basis(lines[i]) / basisTotal, 0, MidpointRounding.AwayFromZero);
                value = Math.Max(0L, Math.Min(remaining, value));
                result[i] = value;
                remaining -= value;
            }
            return result;
        }

        private static long[] Allocate(IList<RawLine> lines, decimal denominatorUnused, Func<RawLine, decimal> basis, long total)
        {
            return Allocate(lines, 0L, basis, total);
        }

        private static ProductPerformanceRow BuildAggregate(
            IList<RawLine> lines, int productId, string productName, string grade, string label, DateTime? bucketDate)
        {
            decimal allocated = lines.Sum(x => x.AllocatedWeight);
            decimal saleable = lines.Sum(x => x.SaleableWeight);
            decimal loss = lines.Sum(x => x.PercentageLoss + x.AdditionalLoss);
            long gross = lines.Sum(x => x.LineAmount);
            long commission = lines.Sum(x => x.AllocatedCommission);
            long freight = lines.Sum(x => x.AllocatedFreight);
            return new ProductPerformanceRow
            {
                Label = label,
                BucketDate = bucketDate,
                ProductId = productId,
                ProductName = productName,
                GradeSnapshot = grade,
                InvoiceCount = lines.Select(x => x.InvoiceId).Distinct().Count(),
                TicketCount = lines.Select(x => x.TicketId).Distinct().Count(),
                AllocatedWeightKg = allocated,
                SaleableWeightKg = saleable,
                TotalLossKg = loss,
                LossPercent = allocated <= 0m ? 0m : loss / allocated * 100m,
                GrossSalesRial = gross,
                CommissionRial = commission,
                FreightRial = freight,
                OtherDeductionsRial = lines.Sum(x => x.AllocatedOtherDeductions),
                SystemNetRial = lines.Sum(x => x.AllocatedSystemNet),
                AverageSaleRateRialPerKg = saleable <= 0m ? 0m : gross / saleable,
                FreightRialPerKg = allocated <= 0m ? 0m : freight / allocated
            };
        }

        private static DateTime Bucket(DateTime date, string mode, PersianCalendar calendar)
        {
            if (mode == "WEEK") return DashboardDateRangeResolver.StartOfIranianWeek(date);
            if (mode == "MONTH") return DashboardDateRangeResolver.StartOfPersianMonth(date, calendar);
            return date.Date;
        }

        private static decimal ParseDecimal(string value)
        {
            decimal result;
            if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result))
                throw new InvalidOperationException("مقدار وزن یا افت ذخیره‌شده قابل تحلیل نیست.");
            return result;
        }
    }
}