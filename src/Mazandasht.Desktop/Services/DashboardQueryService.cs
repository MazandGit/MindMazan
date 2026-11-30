using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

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
            var result = new List<DailyWeighSummary>();
            var start = DateTime.Today.AddDays(-6);
            var byDate = new Dictionary<DateTime, DailyWeighSummary>();
            for (int i = 0; i < 7; i++)
            {
                DateTime day = start.AddDays(i).Date;
                var row = new DailyWeighSummary { LocalDate = day, TicketCount = 0, NetKg = 0m };
                byDate.Add(day, row);
                result.Add(row);
            }

            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT d.DocumentDate,w.NetKg
FROM WeighTickets w INNER JOIN Documents d ON d.Id=w.DocumentId
WHERE date(d.DocumentDate)>=date(@from) AND date(d.DocumentDate)<=date('now','localtime')", c))
            {
                cmd.Parameters.AddWithValue("@from", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        DateTime documentDate;
                        if (!DateTime.TryParse(reader.GetString(0), CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind, out documentDate)) continue;
                        DateTime localDay = documentDate.ToLocalTime().Date;
                        DailyWeighSummary row;
                        if (!byDate.TryGetValue(localDay, out row)) continue;

                        decimal netKg;
                        if (!decimal.TryParse(reader.GetString(1), NumberStyles.Number,
                            CultureInfo.InvariantCulture, out netKg)) continue;
                        row.TicketCount++;
                        row.NetKg += netKg;
                    }
                }
            }
            return result;
        }
    }
}
