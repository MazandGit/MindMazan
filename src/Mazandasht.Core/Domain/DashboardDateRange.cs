using System;
using System.Globalization;

namespace Mazandasht.Core.Domain
{
    /// <summary>Resolved inclusive local-date range used by reports and dashboard displays.</summary>
    public sealed class DashboardDateRange
    {
        public string Preset { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public string DisplayLabel { get; set; }
        public string SuggestedGrouping { get; set; }
    }

    /// <summary>
    /// Resolves dashboard presets using the Iranian Saturday-first week and Persian-calendar months.
    /// The returned dates are local calendar dates; persistence/query layers convert them to ISO dates.
    /// </summary>
    public static class DashboardDateRangeResolver
    {
        public const string Today = "TODAY";
        public const string Yesterday = "YESTERDAY";
        public const string Last7Days = "LAST_7_DAYS";
        public const string ThisWeek = "THIS_WEEK";
        public const string LastWeek = "LAST_WEEK";
        public const string ThisMonth = "THIS_MONTH";
        public const string LastMonth = "LAST_MONTH";
        public const string PeriodToDate = "PERIOD_TO_DATE";
        public const string Custom = "CUSTOM";

        public static string NormalizePreset(string value)
        {
            string key = (value ?? string.Empty).Trim().ToUpperInvariant();
            switch (key)
            {
                case Today:
                case Yesterday:
                case Last7Days:
                case ThisWeek:
                case LastWeek:
                case ThisMonth:
                case LastMonth:
                case PeriodToDate:
                case Custom:
                    return key;
                default:
                    return Last7Days;
            }
        }

        public static DashboardDateRange Resolve(
            string preset,
            DateTime today,
            DateTime? periodStartDate,
            DateTime? customFromDate,
            DateTime? customToDate)
        {
            DateTime end = today.Date;
            DateTime start;
            string key = NormalizePreset(preset);
            var persian = new PersianCalendar();

            switch (key)
            {
                case Today:
                    start = end;
                    break;
                case Yesterday:
                    start = end.AddDays(-1);
                    end = start;
                    break;
                case Last7Days:
                    start = end.AddDays(-6);
                    break;
                case ThisWeek:
                    start = StartOfIranianWeek(end);
                    break;
                case LastWeek:
                    end = StartOfIranianWeek(end).AddDays(-1);
                    start = end.AddDays(-6);
                    break;
                case ThisMonth:
                    start = StartOfPersianMonth(end, persian);
                    break;
                case LastMonth:
                    start = persian.AddMonths(StartOfPersianMonth(end, persian), -1).Date;
                    end = StartOfPersianMonth(end, persian).AddDays(-1);
                    break;
                case PeriodToDate:
                    if (!periodStartDate.HasValue)
                        throw new InvalidOperationException("تاریخ ابتدای دوره در تنظیمات داشبورد تعیین نشده است.");
                    start = periodStartDate.Value.Date;
                    if (start > end)
                        throw new InvalidOperationException("تاریخ ابتدای دوره نمی‌تواند بعد از روز جاری باشد.");
                    break;
                case Custom:
                    if (!customFromDate.HasValue || !customToDate.HasValue)
                        throw new InvalidOperationException("برای بازه دلخواه، تاریخ شروع و پایان باید مشخص شوند.");
                    start = customFromDate.Value.Date;
                    end = customToDate.Value.Date;
                    if (start > end)
                        throw new ArgumentException("تاریخ شروع بازه نباید بعد از تاریخ پایان باشد.");
                    break;
                default:
                    start = end.AddDays(-6);
                    key = Last7Days;
                    break;
            }

            return new DashboardDateRange
            {
                Preset = key,
                FromDate = start,
                ToDate = end,
                DisplayLabel = FormatPersianDate(start, persian) + " تا " + FormatPersianDate(end, persian),
                SuggestedGrouping = GetSuggestedGrouping(start, end)
            };
        }

        public static DateTime StartOfIranianWeek(DateTime date)
        {
            // .NET: Sunday=0 ... Saturday=6. Iranian week starts on Saturday.
            int daysSinceSaturday = ((int)date.DayOfWeek + 1) % 7;
            return date.Date.AddDays(-daysSinceSaturday);
        }

        public static DateTime StartOfPersianMonth(DateTime date, PersianCalendar calendar)
        {
            if (calendar == null) throw new ArgumentNullException(nameof(calendar));
            return calendar.ToDateTime(calendar.GetYear(date), calendar.GetMonth(date), 1, 0, 0, 0, 0).Date;
        }

        public static string FormatPersianDate(DateTime date)
        {
            return FormatPersianDate(date, new PersianCalendar());
        }

        private static string FormatPersianDate(DateTime date, PersianCalendar calendar)
        {
            return calendar.GetYear(date).ToString("0000", CultureInfo.InvariantCulture) + "/"
                + calendar.GetMonth(date).ToString("00", CultureInfo.InvariantCulture) + "/"
                + calendar.GetDayOfMonth(date).ToString("00", CultureInfo.InvariantCulture);
        }

        public static string GetSuggestedGrouping(DateTime fromDate, DateTime toDate)
        {
            int days = Math.Max(1, (toDate.Date - fromDate.Date).Days + 1);
            if (days <= 31) return "DAY";
            if (days <= 366) return "WEEK";
            return "MONTH";
        }
    }
}