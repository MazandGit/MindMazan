using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    public sealed class PurchaseLineInput
    {
        public decimal WeighbridgeNetKg { get; set; }
        public int BasketCount { get; set; }
        public decimal BasketUnitKg { get; set; }
        public bool DeductBasketWeight { get; set; }
        public decimal LossPercent { get; set; }
        public decimal WastePercent { get; set; }
        public decimal UnitPriceRial { get; set; }
    }

    public sealed class PurchaseLineResult
    {
        public decimal WeightAfterBasketKg { get; set; }
        public decimal PayableKg { get; set; }
        public long AmountRial { get; set; }
    }

    public sealed class SaleSettlementAnalysis
    {
        public long DeclaredAmountRial { get; set; }
        public long SystemCalculatedGrossRial { get; set; }
        public long CommissionRial { get; set; }
        public long TransportRial { get; set; }
        public long MiscellaneousRial { get; set; }
        public long SystemCalculatedNetRial { get; set; }
        public long DeclaredNetRial { get; set; }
        public long NetVarianceRial { get; set; }
        public decimal NetVariancePercent { get; set; }
    }

    public static class InvoiceMath
    {
        public static PurchaseLineResult CalculatePurchaseLine(PurchaseLineInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.WeighbridgeNetKg < 0m || input.BasketCount < 0 || input.BasketUnitKg < 0m)
                throw new ArgumentOutOfRangeException(nameof(input));
            ValidatePercent(input.LossPercent, nameof(input.LossPercent));
            ValidatePercent(input.WastePercent, nameof(input.WastePercent));
            if (input.UnitPriceRial < 0m) throw new ArgumentOutOfRangeException(nameof(input.UnitPriceRial));

            decimal afterBasket = input.WeighbridgeNetKg -
                (input.DeductBasketWeight ? input.BasketCount * input.BasketUnitKg : 0m);
            if (afterBasket < 0m) throw new InvalidOperationException("Basket tare exceeds the source net weight.");
            decimal payable = afterBasket * (1m - input.LossPercent / 100m) * (1m - input.WastePercent / 100m);
            return new PurchaseLineResult {
                WeightAfterBasketKg = afterBasket,
                PayableKg = payable,
                AmountRial = checked((long)decimal.Round(payable * input.UnitPriceRial, 0, MidpointRounding.AwayFromZero))
            };
        }

        public static long CalculateInvoiceTotal(IEnumerable<long> lineAmounts, long discountRial, long vatRial, long otherAdjustmentsRial)
        {
            if (lineAmounts == null) throw new ArgumentNullException(nameof(lineAmounts));
            if (discountRial < 0 || vatRial < 0) throw new ArgumentOutOfRangeException("Discount/VAT cannot be negative.");
            long subtotal = lineAmounts.Aggregate(0L, (sum, value) => checked(sum + value));
            long total = checked(subtotal - discountRial + vatRial + otherAdjustmentsRial);
            if (total < 0) throw new InvalidOperationException("Invoice total cannot be negative.");
            return total;
        }

        public static long Outstanding(long invoiceTotalRial, IEnumerable<long> allocatedPaymentsRial)
        {
            if (invoiceTotalRial < 0) throw new ArgumentOutOfRangeException(nameof(invoiceTotalRial));
            long paid = (allocatedPaymentsRial ?? Enumerable.Empty<long>())
                .Aggregate(0L, (sum, value) => checked(sum + value));
            if (paid < 0) throw new ArgumentOutOfRangeException(nameof(allocatedPaymentsRial));
            return invoiceTotalRial - paid;
        }

        public static SaleSettlementAnalysis CompareSaleSettlement(long declaredAmountRial,
            long systemCalculatedGrossRial, decimal commissionPercent, long transportRial,
            long miscellaneousRial, long declaredNetRial)
        {
            if (declaredAmountRial < 0 || systemCalculatedGrossRial < 0 ||
                transportRial < 0 || miscellaneousRial < 0 || declaredNetRial < 0)
                throw new ArgumentOutOfRangeException("Amounts cannot be negative.");
            ValidatePercent(commissionPercent, nameof(commissionPercent));
            long commission = checked((long)decimal.Round(
                systemCalculatedGrossRial * commissionPercent / 100m, 0, MidpointRounding.AwayFromZero));
            long systemNet = checked(systemCalculatedGrossRial - commission - transportRial - miscellaneousRial);
            long variance = declaredNetRial - systemNet;
            decimal variancePercent = systemNet == 0 ? 0m : variance * 100m / Math.Abs((decimal)systemNet);
            return new SaleSettlementAnalysis {
                DeclaredAmountRial = declaredAmountRial,
                SystemCalculatedGrossRial = systemCalculatedGrossRial,
                CommissionRial = commission,
                TransportRial = transportRial,
                MiscellaneousRial = miscellaneousRial,
                SystemCalculatedNetRial = systemNet,
                DeclaredNetRial = declaredNetRial,
                NetVarianceRial = variance,
                NetVariancePercent = variancePercent
            };
        }

        private static void ValidatePercent(decimal value, string name)
        {
            if (value < 0m || value > 100m) throw new ArgumentOutOfRangeException(name);
        }
    }
}
