using System;
using System.Collections.Generic;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class PurchaseInvoiceMathTests
    {
        [Test]
        public void CalculatesInvoiceFromFinalNetWeightsAndKeepsAgreementSeparate()
        {
            var result = PurchaseInvoiceMath.Calculate(new[]
            {
                new PurchaseInvoiceLineInput { NetWeightKg = 100.25m, PurchaseRateRialPerKg = 12000.5m },
                new PurchaseInvoiceLineInput { NetWeightKg = 20.5m, PurchaseRateRialPerKg = 15000m }
            }, 10000, 20000, 5000, 2000, 1520000);

            Assert.That(result.Lines.Count, Is.EqualTo(2));
            Assert.That(result.Lines[0].RawAmountRial, Is.EqualTo(1203050.125m));
            Assert.That(result.BaseAmountRawRial, Is.EqualTo(1510550.125m));
            Assert.That(result.BaseAmountRial, Is.EqualTo(1510550L));
            Assert.That(result.CalculatedFinalRial, Is.EqualTo(1527550L));
            Assert.That(result.FinalAmountRial, Is.EqualTo(1520000L));
            Assert.That(result.AgreementDifferenceRial, Is.EqualTo(-7550L));
        }

        [Test]
        public void RoundsFinalCalculatedInvoiceOnlyOnceToWholeRial()
        {
            var result = PurchaseInvoiceMath.Calculate(new[]
            {
                new PurchaseInvoiceLineInput { NetWeightKg = 1m, PurchaseRateRialPerKg = 10.5m },
                new PurchaseInvoiceLineInput { NetWeightKg = 1m, PurchaseRateRialPerKg = 10.5m }
            }, 0, 0, 0, 0, null);

            Assert.That(result.BaseAmountRawRial, Is.EqualTo(21m));
            Assert.That(result.BaseAmountRial, Is.EqualTo(21L));
            Assert.That(result.CalculatedFinalRial, Is.EqualTo(21L));
            Assert.That(result.FinalAmountRial, Is.EqualTo(21L));
            Assert.That(result.AgreedFinalRial, Is.Null);
        }

        [Test]
        public void RejectsEmptyNegativeOrImpossibleInvoiceInputs()
        {
            Assert.Throws<ArgumentException>(() => PurchaseInvoiceMath.Calculate(
                new List<PurchaseInvoiceLineInput>(), 0, 0, 0, 0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => PurchaseInvoiceMath.Calculate(
                new[] { new PurchaseInvoiceLineInput { NetWeightKg = -1m, PurchaseRateRialPerKg = 10m } }, 0, 0, 0, 0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => PurchaseInvoiceMath.Calculate(
                new[] { new PurchaseInvoiceLineInput { NetWeightKg = 1m, PurchaseRateRialPerKg = 10m } }, -1, 0, 0, 0, null));
            Assert.Throws<InvalidOperationException>(() => PurchaseInvoiceMath.Calculate(
                new[] { new PurchaseInvoiceLineInput { NetWeightKg = 1m, PurchaseRateRialPerKg = 10m } }, 11, 0, 0, 0, null));
        }
    }
}