using System;
using System.Globalization;
using Mazandasht.Core;
using NUnit.Framework;

public class PayrollEstimateTests
{
    private static readonly DateTime Start = new PersianCalendar().ToDateTime(1404, 7, 1, 0, 0, 0, 0);

    [Test]
    public void SeparatesAdvancesFromNet()
    {
        var p = new PayrollEstimate(Start, 20, 100, 120, 80, 200, -50, 300, 1800);
        Assert.That(p.Gross, Is.EqualTo(2200));
        Assert.That(p.Net, Is.EqualTo(2000));
        Assert.That(p.Balance, Is.EqualTo(-150));
    }

    [Test]
    public void RejectsInvalidDaysSignsAndOverflow()
    {
        Assert.Throws<ArgumentException>(() => new PayrollEstimate(Start,31,1,0,0,0,0,0,0));
        Assert.Throws<ArgumentException>(() => new PayrollEstimate(Start,1,1,0,0,0,0,-1,0));
        Assert.Throws<OverflowException>(() => new PayrollEstimate(Start,2,long.MaxValue,0,0,0,0,0,0));
    }
}
