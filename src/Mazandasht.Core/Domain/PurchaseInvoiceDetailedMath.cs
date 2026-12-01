using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    /// <summary>Defines whether an invoice adjustment is entered as a fixed Rial amount or as a percentage.</summary>
    public enum InvoiceAdjustmentMode
    {
        FixedRial = 0,
        Percentage = 1
    }

    /// <summary>Manual invoice adjustment input. Percentages are never loaded from a hard-coded legal rate.</summary>
    public sealed class InvoiceAdjustmentInput
    {
        /// <summary>Gets or sets the adjustment calculation mode.</summary>
        public InvoiceAdjustmentMode Mode { get; set; }

        /// <summary>Gets or sets a fixed adjustment amount in whole Rial when Mode is FixedRial.</summary>
        public long FixedAmountRial { get; set; }

        /// <summary>Gets or sets the percentage when Mode is Percentage.</summary>
        public decimal Percent { get; set; }
    }

    /// <summary>One source weigh-ticket line in a detailed purchase invoice draft.</summary>
    public sealed class PurchaseInvoiceDetailedLineInput
    {
        /// <summary>Gets or sets the immutable source net weight from the weigh-ticket snapshot.</summary>
        public decimal SourceNetWeightKg { get; set; }

        /// <summary>Gets or sets the negotiated loss percentage applied to source net weight.</summary>
        public decimal LossPercent { get; set; }

        /// <summary>Gets or sets additional manually agreed waste/deduction in kilograms.</summary>
        public decimal WasteKg { get; set; }

        /// <summary>Gets or sets the purchase rate in Rial per payable kilogram.</summary>
        public decimal PurchaseRateRialPerKg { get; set; }
    }

    /// <summary>Auditable result for a purchase invoice product line.</summary>
    public sealed class PurchaseInvoiceDetailedLineCalculation
    {
        /// <summary>Gets or sets the immutable source net weight.</summary>
        public decimal SourceNetWeightKg { get; set; }

        /// <summary>Gets or sets the loss percentage snapshot.</summary>
        public decimal LossPercent { get; set; }

        /// <summary>Gets or sets the calculated percentage loss in kilograms.</summary>
        public decimal PercentageLossKg { get; set; }

        /// <summary>Gets or sets the additional waste deduction in kilograms.</summary>
        public decimal WasteKg { get; set; }

        /// <summary>Gets or sets the final payable weight in kilograms.</summary>
        public decimal PayableWeightKg { get; set; }

        /// <summary>Gets or sets the purchase rate in Rial per kilogram.</summary>
        public decimal PurchaseRateRialPerKg { get; set; }

        /// <summary>Gets or sets the exact unrounded line amount in Rial.</summary>
        public decimal RawAmountRial { get; set; }
    }

    /// <summary>Input for a detailed purchase invoice calculation.</summary>
    public sealed class PurchaseInvoiceDetailedInput
    {
        /// <summary>Gets or sets the invoice lines.</summary>
        public IList<PurchaseInvoiceDetailedLineInput> Lines { get; set; }

        /// <summary>Gets or sets the manual discount as a fixed Rial amount or percentage of the gross line total.</summary>
        public InvoiceAdjustmentInput Discount { get; set; }

        /// <summary>Gets or sets VAT as a fixed Rial amount or percentage of the explicitly supplied taxable base.</summary>
        public InvoiceAdjustmentInput ValueAddedTax { get; set; }

        /// <summary>Gets or sets the manually confirmed VAT taxable base in Rial when VAT is percentage-based.</summary>
        public long? VatTaxableBaseRial { get; set; }

        /// <summary>Gets or sets freight in Rial.</summary>
        public long FreightRial { get; set; }

        /// <summary>Gets or sets purchase commission in Rial.</summary>
        public long CommissionRial { get; set; }

        /// <summary>Gets or sets other additional costs in Rial.</summary>
        public long AdditionalCostsRial { get; set; }

        /// <summary>Gets or sets an optional manager-approved agreed final amount; it never overwrites the calculated total.</summary>
        public long? AgreedFinalRial { get; set; }
    }

    /// <summary>Auditable detailed purchase invoice calculation, including both raw and whole-Rial totals.</summary>
    public sealed class PurchaseInvoiceDetailedCalculation
    {
        /// <summary>Gets or sets calculated line results.</summary>
        public IList<PurchaseInvoiceDetailedLineCalculation> Lines { get; set; }

        /// <summary>Gets or sets the sum of immutable source weights.</summary>
        public decimal SourceNetWeightKg { get; set; }

        /// <summary>Gets or sets the sum of percentage losses.</summary>
        public decimal PercentageLossKg { get; set; }

        /// <summary>Gets or sets the sum of additional waste deductions.</summary>
        public decimal WasteKg { get; set; }

        /// <summary>Gets or sets the total payable weight.</summary>
        public decimal PayableWeightKg { get; set; }

        /// <summary>Gets or sets the exact unrounded line total in Rial.</summary>
        public decimal BaseAmountRawRial { get; set; }

        /// <summary>Gets or sets the rounded base amount for display and persistence.</summary>
        public long BaseAmountRial { get; set; }

        /// <summary>Gets or sets the exact unrounded discount.</summary>
        public decimal DiscountRawRial { get; set; }

        /// <summary>Gets or sets the rounded discount.</summary>
        public long DiscountRial { get; set; }

        /// <summary>Gets or sets the taxable base selected for VAT.</summary>
        public long? VatTaxableBaseRial { get; set; }

        /// <summary>Gets or sets the exact unrounded VAT.</summary>
        public decimal VatRawRial { get; set; }

        /// <summary>Gets or sets the rounded VAT amount.</summary>
        public long VatRial { get; set; }

        /// <summary>Gets or sets freight.</summary>
        public long FreightRial { get; set; }

        /// <summary>Gets or sets purchase commission.</summary>
        public long CommissionRial { get; set; }

        /// <summary>Gets or sets additional costs.</summary>
        public long AdditionalCostsRial { get; set; }

        /// <summary>Gets or sets the exact calculated final amount before whole-Rial rounding.</summary>
        public decimal CalculatedFinalRawRial { get; set; }

        /// <summary>Gets or sets the calculated final amount rounded once to whole Rial.</summary>
        public long CalculatedFinalRial { get; set; }

        /// <summary>Gets or sets the optional agreed final amount.</summary>
        public long? AgreedFinalRial { get; set; }

        /// <summary>Gets or sets the amount used for settlement; agreed amount remains separately auditable.</summary>
        public long FinalAmountRial { get; set; }

        /// <summary>Gets or sets the agreed amount minus the calculated amount.</summary>
        public long AgreementDifferenceRial { get; set; }
    }

    /// <summary>Detailed purchase invoice arithmetic. Source weigh-ticket values are never modified.</summary>
    public static class PurchaseInvoiceDetailedMath
    {
        /// <summary>Calculates line losses, purchase rates, discount, VAT and final whole-Rial amount.</summary>
        public static PurchaseInvoiceDetailedCalculation Calculate(PurchaseInvoiceDetailedInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.Lines == null || input.Lines.Count == 0)
                throw new ArgumentException("Purchase invoice requires at least one source weigh-ticket line.", nameof(input));

            ValidateNonNegative(input.FreightRial, nameof(input.FreightRial));
            ValidateNonNegative(input.CommissionRial, nameof(input.CommissionRial));
            ValidateNonNegative(input.AdditionalCostsRial, nameof(input.AdditionalCostsRial));
            if (input.AgreedFinalRial.HasValue) ValidateNonNegative(input.AgreedFinalRial.Value, nameof(input.AgreedFinalRial));

            var lines = new List<PurchaseInvoiceDetailedLineCalculation>();
            decimal sourceTotal = 0m;
            decimal percentageLossTotal = 0m;
            decimal wasteTotal = 0m;
            decimal payableTotal = 0m;
            decimal baseRaw = 0m;

            foreach (var line in input.Lines)
            {
                if (line == null) throw new ArgumentException("Purchase invoice line cannot be null.", nameof(input));
                if (line.SourceNetWeightKg <= 0m) throw new ArgumentOutOfRangeException(nameof(line.SourceNetWeightKg));
                if (line.LossPercent < 0m || line.LossPercent > 100m)
                    throw new ArgumentOutOfRangeException(nameof(line.LossPercent));
                if (line.WasteKg < 0m) throw new ArgumentOutOfRangeException(nameof(line.WasteKg));
                if (line.PurchaseRateRialPerKg <= 0m)
                    throw new ArgumentOutOfRangeException(nameof(line.PurchaseRateRialPerKg));

                decimal percentageLoss = checked(line.SourceNetWeightKg * line.LossPercent / 100m);
                decimal afterPercentageLoss = line.SourceNetWeightKg - percentageLoss;
                if (line.WasteKg > afterPercentageLoss)
                    throw new InvalidOperationException("Waste deduction cannot exceed the remaining weight on a purchase invoice line.");

                decimal payable = afterPercentageLoss - line.WasteKg;
                if (payable <= 0m)
                    throw new InvalidOperationException("Purchase invoice line must have positive payable weight.");

                decimal amount = checked(payable * line.PurchaseRateRialPerKg);
                baseRaw = checked(baseRaw + amount);
                sourceTotal = checked(sourceTotal + line.SourceNetWeightKg);
                percentageLossTotal = checked(percentageLossTotal + percentageLoss);
                wasteTotal = checked(wasteTotal + line.WasteKg);
                payableTotal = checked(payableTotal + payable);
                lines.Add(new PurchaseInvoiceDetailedLineCalculation
                {
                    SourceNetWeightKg = line.SourceNetWeightKg,
                    LossPercent = line.LossPercent,
                    PercentageLossKg = percentageLoss,
                    WasteKg = line.WasteKg,
                    PayableWeightKg = payable,
                    PurchaseRateRialPerKg = line.PurchaseRateRialPerKg,
                    RawAmountRial = amount
                });
            }

            decimal discountRaw = CalculateAdjustment(input.Discount, baseRaw, nameof(input.Discount));
            if (discountRaw > baseRaw)
                throw new InvalidOperationException("Discount cannot exceed the purchase invoice base amount.");

            decimal afterDiscount = baseRaw - discountRaw;
            decimal vatRaw = 0m;
            if (input.ValueAddedTax != null)
            {
                if (input.ValueAddedTax.Mode == InvoiceAdjustmentMode.Percentage)
                {
                    if (!input.VatTaxableBaseRial.HasValue)
                        throw new InvalidOperationException("A VAT taxable base must be explicitly confirmed when VAT is percentage-based.");
                    if (input.VatTaxableBaseRial.Value < 0 || input.VatTaxableBaseRial.Value > afterDiscount)
                        throw new ArgumentOutOfRangeException(nameof(input.VatTaxableBaseRial));
                    vatRaw = CalculateAdjustment(input.ValueAddedTax, input.VatTaxableBaseRial.Value, nameof(input.ValueAddedTax));
                }
                else
                {
                    vatRaw = CalculateAdjustment(input.ValueAddedTax, 0m, nameof(input.ValueAddedTax));
                }
            }

            decimal finalRaw = checked(afterDiscount + vatRaw + input.FreightRial
                + input.CommissionRial + input.AdditionalCostsRial);
            if (finalRaw < 0m) throw new InvalidOperationException("Purchase invoice final amount cannot be negative.");

            long calculatedFinal = MoneyMath.RoundFinalRial(finalRaw);
            long finalAmount = input.AgreedFinalRial ?? calculatedFinal;

            return new PurchaseInvoiceDetailedCalculation
            {
                Lines = lines,
                SourceNetWeightKg = sourceTotal,
                PercentageLossKg = percentageLossTotal,
                WasteKg = wasteTotal,
                PayableWeightKg = payableTotal,
                BaseAmountRawRial = baseRaw,
                BaseAmountRial = MoneyMath.RoundFinalRial(baseRaw),
                DiscountRawRial = discountRaw,
                DiscountRial = MoneyMath.RoundFinalRial(discountRaw),
                VatTaxableBaseRial = input.VatTaxableBaseRial,
                VatRawRial = vatRaw,
                VatRial = MoneyMath.RoundFinalRial(vatRaw),
                FreightRial = input.FreightRial,
                CommissionRial = input.CommissionRial,
                AdditionalCostsRial = input.AdditionalCostsRial,
                CalculatedFinalRawRial = finalRaw,
                CalculatedFinalRial = calculatedFinal,
                AgreedFinalRial = input.AgreedFinalRial,
                FinalAmountRial = finalAmount,
                AgreementDifferenceRial = input.AgreedFinalRial.HasValue ? input.AgreedFinalRial.Value - calculatedFinal : 0L
            };
        }

        private static decimal CalculateAdjustment(InvoiceAdjustmentInput adjustment, decimal baseRial, string parameterName)
        {
            if (adjustment == null) return 0m;
            switch (adjustment.Mode)
            {
                case InvoiceAdjustmentMode.FixedRial:
                    ValidateNonNegative(adjustment.FixedAmountRial, parameterName);
                    return adjustment.FixedAmountRial;
                case InvoiceAdjustmentMode.Percentage:
                    if (adjustment.Percent < 0m || adjustment.Percent > 100m)
                        throw new ArgumentOutOfRangeException(parameterName, "Percentage must be between 0 and 100.");
                    return checked(baseRial * adjustment.Percent / 100m);
                default:
                    throw new ArgumentOutOfRangeException(parameterName, "Unknown adjustment mode.");
            }
        }

        private static void ValidateNonNegative(long value, string parameterName)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}