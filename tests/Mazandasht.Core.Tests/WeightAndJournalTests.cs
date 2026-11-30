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
        public void WeightRoundingDefaultsToNoRounding()
        {
            var policy = WeightRoundingPolicy.NoRounding();
            Assert.That(WeightMath.ApplyRounding(90.12345m, policy), Is.EqualTo(90.12345m));
        }

        [TestCase(90.126m, 2, WeightRoundingDirection.Nearest, 90.13m)]
        [TestCase(90.121m, 2, WeightRoundingDirection.Down, 90.12m)]
        [TestCase(90.121m, 2, WeightRoundingDirection.Up, 90.13m)]
        public void DecimalWeightRoundingUsesConfiguredDirection(decimal value, int places, WeightRoundingDirection direction, decimal expected)
        {
            Assert.That(WeightMath.ApplyRounding(value, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.DecimalPlaces, DecimalPlaces = places, Direction = direction
            }), Is.EqualTo(expected));
        }

        [TestCase(122.4, WeightRoundingDirection.Nearest, 120)]
        [TestCase(122.4, WeightRoundingDirection.Down, 120)]
        [TestCase(122.4, WeightRoundingDirection.Up, 125)]
        [TestCase(123.1, WeightRoundingDirection.Nearest, 125)]
        public void StepWeightRoundingUsesConfiguredDirection(decimal value, WeightRoundingDirection direction, decimal expected)
        {
            Assert.That(WeightMath.ApplyRounding(value, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.Step, StepKg = 5m, Direction = direction
            }), Is.EqualTo(expected));
        }

        [Test]
        public void WeightRoundingRejectsInvalidPolicyValues()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WeightMath.ApplyRounding(10m,
                new WeightRoundingPolicy { Mode = WeightRoundingMode.Step, StepKg = 0m }));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WeightMath.ApplyRounding(10m,
                new WeightRoundingPolicy { Mode = WeightRoundingMode.DecimalPlaces, DecimalPlaces = 7 }));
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
