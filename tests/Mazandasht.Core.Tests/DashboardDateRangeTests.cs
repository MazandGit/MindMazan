using System;
using System.Globalization;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class DashboardDateRangeTests
    {
        [Test]
        public void LastSevenDaysIncludesTodayAndPreviousSixDays()
        {
            var today = new DateTime(2026, 12, 1);
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.Last7Days, today, null, null, null);
            Assert.That(range.FromDate, Is.EqualTo(new DateTime(2026, 11, 25)));
            Assert.That(range.ToDate, Is.EqualTo(today));
        }

        [Test]
        public void IranianWeekStartsOnSaturday()
        {
            var saturday = new DateTime(2026, 11, 28);
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.ThisWeek, saturday.AddDays(3), null, null, null);
            Assert.That(range.FromDate, Is.EqualTo(saturday));
            Assert.That(range.ToDate, Is.EqualTo(saturday.AddDays(3)));
        }

        [Test]
        public void LastWeekEndsOnFridayBeforeCurrentIranianWeek()
        {
            var currentSaturday = new DateTime(2026, 11, 28);
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.LastWeek, currentSaturday, null, null, null);
            Assert.That(range.FromDate, Is.EqualTo(currentSaturday.AddDays(-7)));
            Assert.That(range.ToDate, Is.EqualTo(currentSaturday.AddDays(-1)));
        }

        [Test]
        public void PersianMonthStartsAtFirstDayOfPersianMonth()
        {
            var pc = new PersianCalendar();
            var today = pc.ToDateTime(1405, 2, 15, 0, 0, 0, 0);
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.ThisMonth, today, null, null, null);
            Assert.That(pc.GetYear(range.FromDate), Is.EqualTo(1405));
            Assert.That(pc.GetMonth(range.FromDate), Is.EqualTo(2));
            Assert.That(pc.GetDayOfMonth(range.FromDate), Is.EqualTo(1));
        }

        [Test]
        public void PeriodToDateRequiresConfiguredStart()
        {
            Assert.Throws<InvalidOperationException>(() =>
                DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.PeriodToDate, new DateTime(2026, 12, 1), null, null, null));
        }

        [Test]
        public void PeriodToDateUsesConfiguredStartAndToday()
        {
            var start = new DateTime(2026, 7, 1);
            var today = new DateTime(2026, 12, 1);
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.PeriodToDate, today, start, null, null);
            Assert.That(range.FromDate, Is.EqualTo(start));
            Assert.That(range.ToDate, Is.EqualTo(today));
        }

        [Test]
        public void CustomRangeRejectsReversedDates()
        {
            Assert.Throws<ArgumentException>(() =>
                DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.Custom, new DateTime(2026, 12, 1), null,
                    new DateTime(2026, 12, 2), new DateTime(2026, 12, 1)));
        }

        [Test]
        public void GroupingScalesWithRangeLength()
        {
            Assert.That(DashboardDateRangeResolver.GetSuggestedGrouping(new DateTime(2026, 12, 1), new DateTime(2026, 12, 7)), Is.EqualTo("DAY"));
            Assert.That(DashboardDateRangeResolver.GetSuggestedGrouping(new DateTime(2026, 1, 1), new DateTime(2026, 4, 1)), Is.EqualTo("WEEK"));
            Assert.That(DashboardDateRangeResolver.GetSuggestedGrouping(new DateTime(2025, 1, 1), new DateTime(2026, 12, 1)), Is.EqualTo("MONTH"));
        }
    }
}