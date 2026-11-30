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

        [Test]
        public void DecimalWeightRoundingUsesConfiguredDirection()
        {
            Assert.That(WeightMath.ApplyRounding(90.126m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.DecimalPlaces, DecimalPlaces = 2, Direction = WeightRoundingDirection.Nearest
            }), Is.EqualTo(90.13m));
            Assert.That(WeightMath.ApplyRounding(90.121m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.DecimalPlaces, DecimalPlaces = 2, Direction = WeightRoundingDirection.Down
            }), Is.EqualTo(90.12m));
            Assert.That(WeightMath.ApplyRounding(90.121m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.DecimalPlaces, DecimalPlaces = 2, Direction = WeightRoundingDirection.Up
            }), Is.EqualTo(90.13m));
        }

        [Test]
        public void StepWeightRoundingUsesConfiguredDirection()
        {
            Assert.That(WeightMath.ApplyRounding(122.4m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.Step, StepKg = 5m, Direction = WeightRoundingDirection.Nearest
            }), Is.EqualTo(120m));
            Assert.That(WeightMath.ApplyRounding(122.4m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.Step, StepKg = 5m, Direction = WeightRoundingDirection.Down
            }), Is.EqualTo(120m));
            Assert.That(WeightMath.ApplyRounding(122.4m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.Step, StepKg = 5m, Direction = WeightRoundingDirection.Up
            }), Is.EqualTo(125m));
            Assert.That(WeightMath.ApplyRounding(123.1m, new WeightRoundingPolicy {
                Mode = WeightRoundingMode.Step, StepKg = 5m, Direction = WeightRoundingDirection.Nearest
            }), Is.EqualTo(125m));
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
