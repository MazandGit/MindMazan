using System;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class ProportionalAllocationTests
    {
        [Test]
        public void DistributesByWeightAndReconcilesExactTotal()
        {
            var result = ProportionalAllocation.Distribute(1000, new decimal[] { 1m, 3m });
            Assert.That(result, Is.EqualTo(new long[] { 250, 750 }));
            Assert.That(result[0] + result[1], Is.EqualTo(1000));
        }

        [Test]
        public void AssignsRoundingRemainderToLastLine()
        {
            var result = ProportionalAllocation.Distribute(100, new decimal[] { 1m, 1m, 1m });
            Assert.That(result, Is.EqualTo(new long[] { 33, 33, 34 }));
            Assert.That(result[0] + result[1] + result[2], Is.EqualTo(100));
        }

        [Test]
        public void PreservesNegativeTotalForAnalyticalCredits()
        {
            var result = ProportionalAllocation.Distribute(-100, new decimal[] { 1m, 1m });
            Assert.That(result, Is.EqualTo(new long[] { -50, -50 }));
            Assert.That(result[0] + result[1], Is.EqualTo(-100));
        }

        [Test]
        public void ZeroTotalDoesNotRequirePositiveBasis()
        {
            var result = ProportionalAllocation.Distribute(0, new decimal[] { 0m, 0m });
            Assert.That(result, Is.EqualTo(new long[] { 0, 0 }));
        }

        [Test]
        public void RejectsNonZeroTotalWithoutPositiveBasis()
        {
            Assert.Throws<InvalidOperationException>(() =>
                ProportionalAllocation.Distribute(1, new decimal[] { 0m, 0m }));
        }

        [Test]
        public void RejectsNegativeAllocationBasis()
        {
            Assert.Throws<ArgumentException>(() =>
                ProportionalAllocation.Distribute(10, new decimal[] { 1m, -1m }));
        }

        [Test]
        public void EmptyBasisIsAllowedOnlyForZeroTotal()
        {
            Assert.That(ProportionalAllocation.Distribute(0, new decimal[0]), Is.Empty);
            Assert.Throws<ArgumentException>(() =>
                ProportionalAllocation.Distribute(10, new decimal[0]));
        }
    }
}