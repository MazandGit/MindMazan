using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    /// <summary>One product/grade row in a purchase invoice calculation request.</summary>
    public sealed class PurchaseInvoiceLineInput
    {
        public decimal NetWeightKg { get; set; }
        public decimal PurchaseRateRialPerKg { get; set; }
    }

    /// <summary>Exact unrounded amount for a purchase invoice line.</summary>
    public sealed class PurchaseInvoiceLineCalculation
    {
        public decimal NetWeightKg { get; set; }
        public decimal PurchaseRateRialPerKg { get; set; }
        public decimal RawAmountRial { get; set; }
    }

    /// <summary>Auditable calculation result; agreed amount never overwrites the calculated amount.</summary>
    public sealed class PurchaseInvoiceCalculation
    {
        public IList<PurchaseInvoiceLineCalculation> Lines { get; set; }
        public decimal BaseAmountRawRial { get; set; }
        public long BaseAmountRial { get; set; }
        public long DiscountRial { get; set; }
        public long FreightRial { get; set; }
        public long CommissionRial { get; set; }
        public long AdditionalCostsRial { get; set; }
        public long CalculatedFinalRial { get; set; }
        public long? AgreedFinalRial { get; set; }
        public long FinalAmountRial { get; set; }
        public long AgreementDifferenceRial { get; set; }
    }

    /// <summary>
    /// Purchase invoice arithmetic. Uses final net weights supplied by source weigh tickets,
    /// retains exact decimal line arithmetic, and rounds the invoice total once to whole Rial.
    /// </summary>
    public static class PurchaseInvoiceMath
    {
        public static PurchaseInvoiceCalculation Calculate(IEnumerable<PurchaseInvoiceLineInput> lines,
            long discountRial, long freightRial, long commissionRial, long additionalCostsRial,
            long? agreedFinalRial)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            if (discountRial < 0) throw new ArgumentOutOfRangeException(nameof(discountRial));
            if (freightRial < 0) throw new ArgumentOutOfRangeException(nameof(freightRial));
            if (commissionRial < 0) throw new ArgumentOutOfRangeException(nameof(commissionRial));
            if (additionalCostsRial < 0) throw new ArgumentOutOfRangeException(nameof(additionalCostsRial));
            if (agreedFinalRial.HasValue && agreedFinalRial.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(agreedFinalRial));

            var calculations = new List<PurchaseInvoiceLineCalculation>();
            decimal baseRaw = 0m;
            foreach (var line in lines)
            {
                if (line == null) throw new ArgumentException("Purchase invoice line cannot be null.", nameof(lines));
                if (line.NetWeightKg < 0m) throw new ArgumentOutOfRangeException(nameof(line.NetWeightKg));
                if (line.PurchaseRateRialPerKg < 0m) throw new ArgumentOutOfRangeException(nameof(line.PurchaseRateRialPerKg));
                decimal amount = checked(line.NetWeightKg * line.PurchaseRateRialPerKg);
                baseRaw = checked(baseRaw + amount);
                calculations.Add(new PurchaseInvoiceLineCalculation
                {
                    NetWeightKg = line.NetWeightKg,
                    PurchaseRateRialPerKg = line.PurchaseRateRialPerKg,
                    RawAmountRial = amount
                });
            }
            if (calculations.Count == 0) throw new ArgumentException("Purchase invoice requires at least one product line.", nameof(lines));

            decimal finalRaw = baseRaw - discountRial + freightRial + commissionRial + additionalCostsRial;
            if (finalRaw < 0m) throw new InvalidOperationException("Discount cannot make the calculated purchase invoice total negative.");

            long calculatedFinal = MoneyMath.RoundFinalRial(finalRaw);
            long finalAmount = agreedFinalRial ?? calculatedFinal;
            return new PurchaseInvoiceCalculation
            {
                Lines = calculations,
                BaseAmountRawRial = baseRaw,
                BaseAmountRial = MoneyMath.RoundFinalRial(baseRaw),
                DiscountRial = discountRial,
                FreightRial = freightRial,
                CommissionRial = commissionRial,
                AdditionalCostsRial = additionalCostsRial,
                CalculatedFinalRial = calculatedFinal,
                AgreedFinalRial = agreedFinalRial,
                FinalAmountRial = finalAmount,
                AgreementDifferenceRial = agreedFinalRial.HasValue ? agreedFinalRial.Value - calculatedFinal : 0L
            };
        }
    }
}