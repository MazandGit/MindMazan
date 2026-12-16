using System;
using System.Globalization;

namespace Mazandasht.Core
{
    // Review only. All amounts in whole rials. Opening is signed.
    public sealed class PayrollEstimate
    {
        public long Gross { get; }
        public long Net { get; }
        public long Balance { get; }
        public PayrollEstimate(DateTime start, long days, long rate, long overtimePay,
            long benefits, long deductions, long opening, long advances, long paid)
        {
            var calendar = new PersianCalendar();
            if (calendar.GetDayOfMonth(start) != 1 || days < 0 ||
                days > calendar.GetDaysInMonth(calendar.GetYear(start), calendar.GetMonth(start)))
                throw new ArgumentException("روز کارکرد خارج از محدوده ماه است.");
            if (rate < 0 || overtimePay < 0 || benefits < 0 || deductions < 0 || advances < 0 || paid < 0)
                throw new ArgumentException("فقط مانده اول دوره می‌تواند منفی باشد.");
            Gross = checked(days * rate + overtimePay + benefits);
            Net = checked(Gross - deductions);
            Balance = (long)((decimal)opening + Net - advances - paid);
        }
    }
}
