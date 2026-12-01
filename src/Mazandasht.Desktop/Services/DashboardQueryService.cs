using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class DailyWeighSummary
    {
        public DateTime LocalDate { get; set; }
        public int TicketCount { get; set; }
        public decimal NetKg { get; set; }
    }

    public sealed class DocumentStatusSummary
    {
        public string Status { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Read-only dashboard queries. These values are recorded activity, not posted inventory.</summary>
    public static class DashboardQueryService
    {
        public static List<DocumentStatusSummary> GetDocumentStatusSummary()
        {
            var rows = new List<DocumentStatusSummary>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT Status,COUNT(*) FROM Documents GROUP BY Status ORDER BY Status", c))
            using (var reader = cmd.ExecuteReader())
                while (reader.Read())
                    rows.Add(new DocumentStatusSummary { Status = reader.GetString(0), Count = reader.GetInt32(1) });
            return rows;
        }

        public static List<DailyWeighSummary> GetLastSevenDaysWeighSummary()
        {
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.Last7Days, DateTime.Today, null, null, null);
            return GetWeighSummary(range);
        }

        public static List<DailyWeighSummary> GetWeighSummary(DashboardDateRange range)
        {
            if (range == null) throw new ArgumentNullException(nameof(range));
            if (range.FromDate.Date > range.ToDate.Date) throw new ArgumentException("بازه زمانی نامعتبر است.");
            string grouping = range.SuggestedGrouping ?? DashboardDateRangeResolver.GetSuggestedGrouping(range.FromDate, range.ToDate);
            var result = new List<DailyWeighSummary>();
            var byBucket = new Dictionary<DateTime, DailyWeighSummary>();
            DateTime first;
            if (grouping == "WEEK") first = DashboardDateRangeResolver.StartOfIranianWeek(range.FromDate);
            else if (grouping == "MONTH") first = DashboardDateRangeResolver.StartOfPersianMonth(range.FromDate, new PersianCalendar());
            else first = range.FromDate.Date;

            DateTime bucket = first;
            var calendar = new PersianCalendar();
            while (bucket <= range.ToDate.Date)
            {
                var row = new DailyWeighSummary { LocalDate = bucket, TicketCount = 0, NetKg = 0m };
                byBucket.Add(bucket, row);
                result.Add(row);
                if (grouping == "WEEK") bucket = bucket.AddDays(7);
                else if (grouping == "MONTH") bucket = calendar.AddMonths(bucket, 1).Date;
                else bucket = bucket.AddDays(1);
            }

            string sql = @"SELECT d.DocumentDate,w.NetKg
FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId
WHERE date(d.DocumentDate)>=date(@fromDate) AND date(d.DocumentDate)<date(@toDateExclusive)";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@fromDate", range.FromDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@toDateExclusive", range.ToDate.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        DateTime documentDate;
                        if (!DateTime.TryParse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out documentDate))
                            continue;
                        if (documentDate.Kind == DateTimeKind.Utc) documentDate = documentDate.ToLocalTime();
                        DateTime localDay = documentDate.Date;
                        DateTime key;
                        if (grouping == "WEEK") key = DashboardDateRangeResolver.StartOfIranianWeek(localDay);
                        else if (grouping == "MONTH") key = DashboardDateRangeResolver.StartOfPersianMonth(localDay, calendar);
                        else key = localDay;

                        DailyWeighSummary target;
                        if (!byBucket.TryGetValue(key, out target)) continue;
                        decimal netKg;
                        if (!decimal.TryParse(reader.GetString(1), NumberStyles.Number, CultureInfo.InvariantCulture, out netKg))
                            continue;
                        target.TicketCount++;
                        target.NetKg += netKg;
                    }
                }
            }
            return result;
        }

    }
}
