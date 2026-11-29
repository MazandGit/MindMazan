using System;
using System.Globalization;

namespace Mazandasht.Desktop.Services
{
    public static class DateFormattingService
    {
        public static string ToPersianDateTime(string isoValue)
        {
            DateTime value;
            if (!DateTime.TryParse(isoValue, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value))
                return isoValue ?? "";
            var pc = new PersianCalendar();
            return string.Format(CultureInfo.GetCultureInfo("fa-IR"), "{0:0000}/{1:00}/{2:00}  {3:00}:{4:00}",
                pc.GetYear(value), pc.GetMonth(value), pc.GetDayOfMonth(value), value.Hour, value.Minute);
        }
    }
}
