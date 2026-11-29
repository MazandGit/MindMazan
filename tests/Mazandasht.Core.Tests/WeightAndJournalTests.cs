using System.Collections.Generic;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class WeightAndJournalTests
    {
        [Test]
        public void WeightKeepsPrecisionUnlessExplicitlyRounded()
        {
            Assert.That(WeightMath.Net(100.123m, 10.001m), Is.EqualTo(90.122m));
            Assert.That(WeightMath.ApplyPrecision(90.126m, 2, false), Is.EqualTo(90.126m));
            Assert.That(WeightMath.ApplyPrecision(90.126m, 2, true), Is.EqualTo(90.13m));
        }

        [Test]
        public void JournalMustBalance()
        {
            var lines = new List<JournalLine>
            {
                new JournalLine { AccountCode = "1101", DebitRial = 1000, CreditRial = 0 },
                new JournalLine { AccountCode = "2101", DebitRial = 0, CreditRial = 1000 }
            };
            Assert.That(JournalEntryValidator.IsBalanced(lines), Is.True);
            lines[1].CreditRial = 999;
            Assert.That(JournalEntryValidator.IsBalanced(lines), Is.False);
        }
    }
}
