using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class MoneyMathTests
    {
        [TestCase(10.4, 10)]
        [TestCase(10.5, 11)]
        [TestCase(-10.5, -11)]
        public void FinalRialRoundsToNearestInteger(decimal input, long expected)
        {
            Assert.That(MoneyMath.RoundFinalRial(input), Is.EqualTo(expected));
        }

        [Test]
        public void TomanIsPresentationConversion()
        {
            Assert.That(MoneyMath.RialToToman(1250), Is.EqualTo(125m));
            Assert.That(MoneyMath.TomanToRial(125m), Is.EqualTo(1250));
        }
    }
}
