using System;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class SalesInvoiceMathTests
    {
        [Test]
        public void CalculatesProductSplitsCommissionFreightAndSellerNet()
        {
            var result = SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 100m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 60m, LossPercent = 5m, SaleRateRialPerKg = 10000m },
                    new SalesInvoiceLineInput { AllocatedWeightKg = 30m, LossPercent = 10m, AdditionalLossKg = 1m, SaleRateRialPerKg = 20000m }
                },
                CommissionMode = InvoiceAdjustmentMode.Percentage,
                CommissionPercent = 10m,
                FreightRial = 20000,
                OtherDeductionsRial = 5000,
                SellerDeclaredNetRial = 960000,
                VarianceWarningThresholdRial = 5000,
                VarianceWarningThresholdPercent = 1m
            });

            Assert.That(result.Lines[0].SaleableWeightKg, Is.EqualTo(57m));
            Assert.That(result.Lines[1].SaleableWeightKg, Is.EqualTo(26m));
            Assert.That(result.GrossSalesRial, Is.EqualTo(1090000L));
            Assert.That(result.CommissionRial, Is.EqualTo(109000L));
            Assert.That(result.SystemNetRial, Is.EqualTo(956000L));
            Assert.That(result.UnallocatedWeightKg, Is.EqualTo(10m));
            Assert.That(result.VarianceRial, Is.EqualTo(4000L));
            Assert.That(result.VariancePercent, Is.EqualTo(4000m / 956000m * 100m));
            Assert.That(result.HasVarianceWarning, Is.True);
            Assert.That(result.RequiresManagerReview, Is.False);
        }

        [Test]
        public void RequiresManagerReviewWhenVarianceThresholdIsExceeded()
        {
            var result = SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 10m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 10m, SaleRateRialPerKg = 1000m }
                },
                CommissionMode = InvoiceAdjustmentMode.FixedRial,
                CommissionFixedRial = 0,
                SellerDeclaredNetRial = 9000,
                VarianceWarningThresholdRial = 500
            });
            Assert.That(result.VarianceRial, Is.EqualTo(-1000L));
            Assert.That(result.RequiresManagerReview, Is.True);
        }

        [Test]
        public void AnyVarianceRequiresReviewWhenNoThresholdHasBeenConfigured()
        {
            var result = SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 10m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 10m, SaleRateRialPerKg = 1000m }
                },
                CommissionMode = InvoiceAdjustmentMode.FixedRial,
                SellerDeclaredNetRial = 10001
            });
            Assert.That(result.HasVarianceWarning, Is.True);
            Assert.That(result.RequiresManagerReview, Is.True);
        }

        [Test]
        public void KeepsAgreedNetSeparateFromSystemNet()
        {
            var result = SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 10m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 10m, SaleRateRialPerKg = 1000m }
                },
                CommissionMode = InvoiceAdjustmentMode.FixedRial,
                SellerDeclaredNetRial = 9900,
                AgreedNetRial = 9900
            });
            Assert.That(result.SystemNetRial, Is.EqualTo(10000L));
            Assert.That(result.FinalNetRial, Is.EqualTo(9900L));
            Assert.That(result.AgreementDifferenceRial, Is.EqualTo(-100L));
        }

        [Test]
        public void RejectsSplitWeightGreaterThanSingleOutboundTicket()
        {
            Assert.Throws<InvalidOperationException>(() => SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 10m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 6m, SaleRateRialPerKg = 1000m },
                    new SalesInvoiceLineInput { AllocatedWeightKg = 5m, SaleRateRialPerKg = 1000m }
                },
                CommissionMode = InvoiceAdjustmentMode.FixedRial
            }));
        }

        [Test]
        public void RejectsLossThatExceedsAllocatedLineWeight()
        {
            Assert.Throws<InvalidOperationException>(() => SalesInvoiceMath.Calculate(new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = 10m,
                Lines = new[]
                {
                    new SalesInvoiceLineInput { AllocatedWeightKg = 10m, LossPercent = 50m, AdditionalLossKg = 6m, SaleRateRialPerKg = 1000m }
                },
                CommissionMode = InvoiceAdjustmentMode.FixedRial
            }));
        }
    }
}