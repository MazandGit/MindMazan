using System.Collections.Generic;
using System.Linq;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Services;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class AdvancedOperationsTests
    {
        [Test]
        public void DirectLoadedAndEmptyReadingsProduceNetWeight()
        {
            Assert.That(WeighbridgePairMath.CalculateNet(18240m, 7240m), Is.EqualTo(11000m));
            Assert.Throws<System.InvalidOperationException>(() =>
                WeighbridgePairMath.ValidatePair("12الف345", "12ب345", 1, 1));
        }

        [Test]
        public void IndirectCaptureRejectsDirectVehicleFields()
        {
            var capture = new WeighbridgeCapture {
                Mode = WeighbridgeEntryMode.Indirect,
                ReadingKind = WeighbridgeReadingKind.Single,
                Source = WeighbridgeReadingSource.Manual,
                PartyId = 12,
                WeightKg = 4200m,
                BasketCount = 80,
                PlateNumber = "12الف345"
            };
            Assert.Throws<System.InvalidOperationException>(() => capture.Validate());
        }

        [Test]
        public void PersianDigitsCanBeParsedFromDeviceLine()
        {
            var profile = new WeighbridgeProtocolProfile {
                RegexPattern = @"(?<weight>[۰-۹٠-٩,]+)\s*kg",
                WeightGroupName = "weight",
                StableToken = "ST",
                UnitMultiplierToKg = 1m
            };
            decimal weight;
            bool stable;
            Assert.That(profile.TryParse("ST ۱۸,۲۴۰ kg", out weight, out stable), Is.True);
            Assert.That(weight, Is.EqualTo(18240m));
            Assert.That(stable, Is.True);
        }

        [Test]
        public void TetaYaohuaCandidateLineParsesWeightButDoesNotAssumeStableFlag()
        {
            var profile = new WeighbridgeProtocolProfile {
                RegexPattern = @"(?<weight>[+-]?[0-9۰-۹٠-٩]+(?:[.,][0-9۰-۹٠-٩]+)?)",
                WeightGroupName = "weight",
                StableToken = "",
                DecimalSeparator = ".",
                UnitMultiplierToKg = 1m
            };
            decimal weight;
            bool stable;
            Assert.That(profile.TryParse("ST,GS,+000018240 kg", out weight, out stable), Is.True);
            Assert.That(weight, Is.EqualTo(18240m));
            Assert.That(stable, Is.False);
        }

        [Test]
        public void PurchaseCalculationAppliesBasketLossAndWasteSeparately()
        {
            var result = InvoiceMath.CalculatePurchaseLine(new PurchaseLineInput {
                WeighbridgeNetKg = 10000m,
                BasketCount = 100,
                BasketUnitKg = 1.5m,
                DeductBasketWeight = true,
                LossPercent = 1m,
                WastePercent = 2m,
                UnitPriceRial = 100000m
            });
            Assert.That(result.WeightAfterBasketKg, Is.EqualTo(9850m));
            Assert.That(result.PayableKg, Is.EqualTo(9556.47m));
            Assert.That(result.AmountRial, Is.EqualTo(955647000L));
        }

        [Test]
        public void DeclaredSaleAmountIsSeparateFromSystemEstimate()
        {
            var result = InvoiceMath.CompareSaleSettlement(100000000L, 112000000L, 5m,
                2000000L, 1000000L, 92000000L);
            Assert.That(result.DeclaredAmountRial, Is.EqualTo(100000000L));
            Assert.That(result.SystemCalculatedGrossRial, Is.EqualTo(112000000L));
            Assert.That(result.CommissionRial, Is.EqualTo(5600000L));
            Assert.That(result.SystemCalculatedNetRial, Is.EqualTo(103400000L));
            Assert.That(result.DeclaredNetRial, Is.EqualTo(92000000L));
            Assert.That(result.NetVarianceRial, Is.EqualTo(-11400000L));
        }

        [Test]
        public void FixedOverheadAllocationPreservesEveryRial()
        {
            var shares = new List<OverheadShare> {
                new OverheadShare { TargetCode = "SORT", DriverValue = 2m },
                new OverheadShare { TargetCode = "WAREHOUSE", DriverValue = 1m }
            };
            var result = WorkforceAllocationMath.AllocateOverhead(100L, CostAllocationDriver.Tonnage, shares);
            Assert.That(result.Sum(x => x.AmountRial), Is.EqualTo(100L));
        }

        [Test]
        public void OverAllocationIsRejectedPerTicketAndStage()
        {
            var allocations = new List<WorkforceAllocation> {
                new WorkforceAllocation { SourceTicketId = 1, WorkStageCode = "RECEIVING", WorkGroupCode = "WG1", AllocatedKg = 700m },
                new WorkforceAllocation { SourceTicketId = 1, WorkStageCode = "RECEIVING", WorkGroupCode = "WG2", AllocatedKg = 400m }
            };
            Assert.Throws<System.InvalidOperationException>(() =>
                WorkforceAllocationMath.ValidateNoOverAllocation(allocations,
                    new Dictionary<long, decimal> { { 1, 1000m } }));
        }

        [Test]
        public void WorkdayReopenRequiresPermissionAndReason()
        {
            Assert.Throws<System.InvalidOperationException>(() =>
                WorkforceAllocationMath.EnsureDayEditable(true, true, ""));
            Assert.Throws<System.UnauthorizedAccessException>(() =>
                WorkforceAllocationMath.EnsureDayEditable(false, false, ""));
            Assert.DoesNotThrow(() =>
                WorkforceAllocationMath.EnsureDayEditable(true, true, "اصلاح کارکرد روزانه"));
        }

        [Test]
        public void WorkforceOverheadRejectsUnimplementedDirectCostAndSupportsEqualShare()
        {
            Assert.Throws<System.NotSupportedException>(() => WorkforceService.ValidateOverheadDriver("DIRECT_COST"));
            Assert.DoesNotThrow(() => WorkforceService.ValidateOverheadDriver("EQUAL_SHARE"));
            Assert.Throws<System.ArgumentException>(() => WorkforceService.ValidateOverheadDriver("UNKNOWN"));
        }

        [Test]
        public void TvWallDefaultsMatchOwnerApproval()
        {
            var config = TvWallDefaults.CreateApproved();
            Assert.That(config.Identity, Is.EqualTo("executive"));
            Assert.That(config.DisplayCount, Is.EqualTo(2));
            Assert.That(config.RotationSeconds, Is.EqualTo(10));
            Assert.That(config.PageKeys.Count, Is.EqualTo(9));
        }

        [Test]
        public void ProviderCatalogIsSafeAndDisabledByDefault()
        {
            var providers = ExternalProviderCatalog.CreateDefaults();
            Assert.That(providers.Select(x => x.Key), Does.Contain("nerkhara"));
            Assert.That(providers.Select(x => x.Key), Does.Contain("frankfurter"));
            Assert.That(providers.Select(x => x.Key), Does.Contain("tabloo"));
            Assert.That(providers.Select(x => x.Key), Does.Contain("custom"));
            Assert.That(providers.All(x => !x.EnabledByDefault), Is.True);
        }
    }
}