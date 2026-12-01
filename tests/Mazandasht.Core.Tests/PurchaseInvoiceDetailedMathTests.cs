using System;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class PurchaseInvoiceDetailedMathTests
    {
        [Test]
        public void CalculatesPerLineLossWasteRateDiscountAndVat()
        {
            var result = PurchaseInvoiceDetailedMath.Calculate(new PurchaseInvoiceDetailedInput
            {
                Lines = new[]
                {
                    new PurchaseInvoiceDetailedLineInput
                    {
                        SourceNetWeightKg = 100m, LossPercent = 5m, WasteKg = 2m,
                        PurchaseRateRialPerKg = 12000m
                    },
                    new PurchaseInvoiceDetailedLineInput
                    {
                        SourceNetWeightKg = 50m, LossPercent = 10m, WasteKg = 0m,
                        PurchaseRateRialPerKg = 10000m
                    }
                },
                Discount = new InvoiceAdjustmentInput { Mode = InvoiceAdjustmentMode.Percentage, Percent = 2m },
                VatTaxableBaseRial = 1534680,
                ValueAddedTax = new InvoiceAdjustmentInput { Mode = InvoiceAdjustmentMode.Percentage, Percent = 10m },
                FreightRial = 10000,
                CommissionRial = 5000,
                AdditionalCostsRial = 2000
            });

            Assert.That(result.Lines[0].PayableWeightKg, Is.EqualTo(93m));
            Assert.That(result.Lines[0].RawAmountRial, Is.EqualTo(1116000m));
            Assert.That(result.Lines[1].PayableWeightKg, Is.EqualTo(45m));
            Assert.That(result.SourceNetWeightKg, Is.EqualTo(150m));
            Assert.That(result.PercentageLossKg, Is.EqualTo(10m));
            Assert.That(result.WasteKg, Is.EqualTo(2m));
            Assert.That(result.PayableWeightKg, Is.EqualTo(138m));
            Assert.That(result.BaseAmountRawRial, Is.EqualTo(1566000m));
            Assert.That(result.DiscountRawRial, Is.EqualTo(31320m));
            Assert.That(result.VatRawRial, Is.EqualTo(153468m));
            Assert.That(result.CalculatedFinalRial, Is.EqualTo(1683828L));
        }

        [Test]
        public void SupportsFixedDiscountAndFixedVat()
        {
            var result = PurchaseInvoiceDetailedMath.Calculate(new PurchaseInvoiceDetailedInput
            {
                Lines = new[]
                {
                    new PurchaseInvoiceDetailedLineInput
                    {
                        SourceNetWeightKg = 10m, PurchaseRateRialPerKg = 1000m
                    }
                },
                Discount = new InvoiceAdjustmentInput { Mode = InvoiceAdjustmentMode.FixedRial, FixedAmountRial = 500 },
                ValueAddedTax = new InvoiceAdjustmentInput { Mode = InvoiceAdjustmentMode.FixedRial, FixedAmountRial = 900 }
            });

            Assert.That(result.CalculatedFinalRial, Is.EqualTo(10400L));
            Assert.That(result.DiscountRial, Is.EqualTo(500L));
            Assert.That(result.VatRial, Is.EqualTo(900L));
        }

        [Test]
        public void RequiresExplicitVatBaseForPercentageVat()
        {
            Assert.Throws<InvalidOperationException>(() => PurchaseInvoiceDetailedMath.Calculate(
                new PurchaseInvoiceDetailedInput
                {
                    Lines = new[]
                    {
                        new PurchaseInvoiceDetailedLineInput { SourceNetWeightKg = 10m, PurchaseRateRialPerKg = 1000m }
                    },
                    ValueAddedTax = new InvoiceAdjustmentInput { Mode = InvoiceAdjustmentMode.Percentage, Percent = 10m }
                }));
        }

        [Test]
        public void KeepsAgreedAmountSeparateFromCalculatedAmount()
        {
            var result = PurchaseInvoiceDetailedMath.Calculate(new PurchaseInvoiceDetailedInput
            {
                Lines = new[]
                {
                    new PurchaseInvoiceDetailedLineInput { SourceNetWeightKg = 10m, PurchaseRateRialPerKg = 1000m }
                },
                AgreedFinalRial = 9800
            });
            Assert.That(result.CalculatedFinalRial, Is.EqualTo(10000L));
            Assert.That(result.FinalAmountRial, Is.EqualTo(9800L));
            Assert.That(result.AgreementDifferenceRial, Is.EqualTo(-200L));
        }

        [Test]
        public void RejectsLossOrWasteThatExceedsSourceWeight()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PurchaseInvoiceDetailedMath.Calculate(
                new PurchaseInvoiceDetailedInput
                {
                    Lines = new[]
                    {
                        new PurchaseInvoiceDetailedLineInput { SourceNetWeightKg = 10m, LossPercent = 101m, PurchaseRateRialPerKg = 1m }
                    }
                }));
            Assert.Throws<InvalidOperationException>(() => PurchaseInvoiceDetailedMath.Calculate(
                new PurchaseInvoiceDetailedInput
                {
                    Lines = new[]
                    {
                        new PurchaseInvoiceDetailedLineInput { SourceNetWeightKg = 10m, LossPercent = 50m, WasteKg = 6m, PurchaseRateRialPerKg = 1m }
                    }
                }));
        }
    }
}