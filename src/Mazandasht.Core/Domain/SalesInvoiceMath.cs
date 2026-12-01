using System;
using System.Collections.Generic;

namespace Mazandasht.Core.Domain
{
    /// <summary>One product/grade split line derived from a single outbound weigh ticket.</summary>
    public sealed class SalesInvoiceLineInput
    {
        /// <summary>Gets or sets the allocated weight from the source outbound ticket.</summary>
        public decimal AllocatedWeightKg { get; set; }

        /// <summary>Gets or sets the percentage loss for this product line.</summary>
        public decimal LossPercent { get; set; }

        /// <summary>Gets or sets additional manually agreed loss in kilograms.</summary>
        public decimal AdditionalLossKg { get; set; }

        /// <summary>Gets or sets the sale rate in Rial per saleable kilogram.</summary>
        public decimal SaleRateRialPerKg { get; set; }
    }

    /// <summary>Input for a seller settlement invoice linked to exactly one outbound ticket.</summary>
    public sealed class SalesInvoiceInput
    {
        /// <summary>Gets or sets the source outbound weigh-ticket net weight.</summary>
        public decimal SourceOutboundNetWeightKg { get; set; }

        /// <summary>Gets or sets the product/grade detail lines.</summary>
        public IList<SalesInvoiceLineInput> Lines { get; set; }

        /// <summary>Gets or sets the commission calculation mode.</summary>
        public InvoiceAdjustmentMode CommissionMode { get; set; }

        /// <summary>Gets or sets the commission percentage when CommissionMode is Percentage.</summary>
        public decimal CommissionPercent { get; set; }

        /// <summary>Gets or sets a fixed commission amount when CommissionMode is FixedRial.</summary>
        public long CommissionFixedRial { get; set; }

        /// <summary>Gets or sets freight deducted from the seller net in Rial.</summary>
        public long FreightRial { get; set; }

        /// <summary>Gets or sets other seller deductions in Rial.</summary>
        public long OtherDeductionsRial { get; set; }

        /// <summary>Gets or sets the net amount declared by the seller, if supplied.</summary>
        public long? SellerDeclaredNetRial { get; set; }

        /// <summary>Gets or sets an optional amount threshold for a variance warning.</summary>
        public long? VarianceWarningThresholdRial { get; set; }

        /// <summary>Gets or sets an optional percentage threshold for a variance warning.</summary>
        public decimal? VarianceWarningThresholdPercent { get; set; }

        /// <summary>Gets or sets an optional manager-approved agreed net amount; it never overwrites system net.</summary>
        public long? AgreedNetRial { get; set; }
    }

    /// <summary>Auditable calculation result for seller net reconciliation.</summary>
    public sealed class SalesInvoiceCalculation
    {
        /// <summary>Gets or sets the calculated product lines.</summary>
        public IList<SalesInvoiceLineCalculation> Lines { get; set; }

        /// <summary>Gets or sets total weight allocated to product lines.</summary>
        public decimal AllocatedWeightKg { get; set; }

        /// <summary>Gets or sets weight not allocated to any product line.</summary>
        public decimal UnallocatedWeightKg { get; set; }

        /// <summary>Gets or sets total additional line losses.</summary>
        public decimal AdditionalLossKg { get; set; }

        /// <summary>Gets or sets total percentage losses.</summary>
        public decimal PercentageLossKg { get; set; }

        /// <summary>Gets or sets total saleable weight.</summary>
        public decimal SaleableWeightKg { get; set; }

        /// <summary>Gets or sets the exact unrounded gross sales amount.</summary>
        public decimal GrossSalesRawRial { get; set; }

        /// <summary>Gets or sets gross sales rounded for display.</summary>
        public long GrossSalesRial { get; set; }

        /// <summary>Gets or sets the exact commission amount before rounding.</summary>
        public decimal CommissionRawRial { get; set; }

        /// <summary>Gets or sets the rounded commission.</summary>
        public long CommissionRial { get; set; }

        /// <summary>Gets or sets freight.</summary>
        public long FreightRial { get; set; }

        /// <summary>Gets or sets other deductions.</summary>
        public long OtherDeductionsRial { get; set; }

        /// <summary>Gets or sets the exact system net before whole-Rial rounding.</summary>
        public decimal SystemNetRawRial { get; set; }

        /// <summary>Gets or sets system net rounded once to whole Rial.</summary>
        public long SystemNetRial { get; set; }

        /// <summary>Gets or sets the seller-declared net.</summary>
        public long? SellerDeclaredNetRial { get; set; }

        /// <summary>Gets or sets seller-declared net minus system net.</summary>
        public long? VarianceRial { get; set; }

        /// <summary>Gets or sets absolute variance as a percentage of system net.</summary>
        public decimal? VariancePercent { get; set; }

        /// <summary>Gets or sets whether a non-zero variance should be displayed as a warning.</summary>
        public bool HasVarianceWarning { get; set; }

        /// <summary>Gets or sets whether the variance exceeds the configured threshold and requires manager review.</summary>
        public bool RequiresManagerReview { get; set; }

        /// <summary>Gets or sets the optional manager-approved agreed net.</summary>
        public long? AgreedNetRial { get; set; }

        /// <summary>Gets or sets the final amount used for settlement without changing the system calculation.</summary>
        public long FinalNetRial { get; set; }

        /// <summary>Gets or sets the agreed amount minus system net.</summary>
        public long AgreementDifferenceRial { get; set; }
    }

    /// <summary>Calculation for a sales invoice from one outbound ticket and a seller-declared net reconciliation.</summary>
    public sealed class SalesInvoiceLineCalculation
    {
        /// <summary>Gets or sets the allocated source weight.</summary>
        public decimal AllocatedWeightKg { get; set; }

        /// <summary>Gets or sets the line loss percentage.</summary>
        public decimal LossPercent { get; set; }

        /// <summary>Gets or sets percentage loss in kilograms.</summary>
        public decimal PercentageLossKg { get; set; }

        /// <summary>Gets or sets additional loss in kilograms.</summary>
        public decimal AdditionalLossKg { get; set; }

        /// <summary>Gets or sets saleable weight.</summary>
        public decimal SaleableWeightKg { get; set; }

        /// <summary>Gets or sets the sale rate in Rial per kilogram.</summary>
        public decimal SaleRateRialPerKg { get; set; }

        /// <summary>Gets or sets the exact unrounded line amount.</summary>
        public decimal RawAmountRial { get; set; }
    }

    /// <summary>Seller invoice arithmetic. The source outbound ticket remains unchanged.</summary>
    public static class SalesInvoiceMath
    {
        /// <summary>Calculates split product sales, commission, deductions and seller net variance.</summary>
        public static SalesInvoiceCalculation Calculate(SalesInvoiceInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.SourceOutboundNetWeightKg <= 0m)
                throw new ArgumentOutOfRangeException(nameof(input.SourceOutboundNetWeightKg));
            if (input.Lines == null || input.Lines.Count == 0)
                throw new ArgumentException("A sales invoice requires at least one product split line.", nameof(input));
            ValidateNonNegative(input.CommissionFixedRial, nameof(input.CommissionFixedRial));
            ValidateNonNegative(input.FreightRial, nameof(input.FreightRial));
            ValidateNonNegative(input.OtherDeductionsRial, nameof(input.OtherDeductionsRial));
            if (input.SellerDeclaredNetRial.HasValue) ValidateNonNegative(input.SellerDeclaredNetRial.Value, nameof(input.SellerDeclaredNetRial));
            if (input.AgreedNetRial.HasValue) ValidateNonNegative(input.AgreedNetRial.Value, nameof(input.AgreedNetRial));
            if (input.VarianceWarningThresholdRial.HasValue) ValidateNonNegative(input.VarianceWarningThresholdRial.Value, nameof(input.VarianceWarningThresholdRial));
            if (input.VarianceWarningThresholdPercent.HasValue
                && (input.VarianceWarningThresholdPercent.Value < 0m || input.VarianceWarningThresholdPercent.Value > 100m))
                throw new ArgumentOutOfRangeException(nameof(input.VarianceWarningThresholdPercent));

            var lines = new List<SalesInvoiceLineCalculation>();
            decimal allocated = 0m;
            decimal percentageLossTotal = 0m;
            decimal additionalLossTotal = 0m;
            decimal saleableTotal = 0m;
            decimal grossRaw = 0m;

            foreach (var line in input.Lines)
            {
                if (line == null) throw new ArgumentException("Sales invoice line cannot be null.", nameof(input));
                if (line.AllocatedWeightKg <= 0m) throw new ArgumentOutOfRangeException(nameof(line.AllocatedWeightKg));
                if (line.LossPercent < 0m || line.LossPercent > 100m)
                    throw new ArgumentOutOfRangeException(nameof(line.LossPercent));
                if (line.AdditionalLossKg < 0m) throw new ArgumentOutOfRangeException(nameof(line.AdditionalLossKg));
                if (line.SaleRateRialPerKg <= 0m) throw new ArgumentOutOfRangeException(nameof(line.SaleRateRialPerKg));

                decimal percentageLoss = checked(line.AllocatedWeightKg * line.LossPercent / 100m);
                decimal afterPercentageLoss = line.AllocatedWeightKg - percentageLoss;
                if (line.AdditionalLossKg > afterPercentageLoss)
                    throw new InvalidOperationException("Additional loss cannot exceed the remaining allocated weight.");
                decimal saleable = afterPercentageLoss - line.AdditionalLossKg;
                if (saleable <= 0m)
                    throw new InvalidOperationException("Each sales invoice line must have positive saleable weight.");
                decimal amount = checked(saleable * line.SaleRateRialPerKg);

                allocated = checked(allocated + line.AllocatedWeightKg);
                percentageLossTotal = checked(percentageLossTotal + percentageLoss);
                additionalLossTotal = checked(additionalLossTotal + line.AdditionalLossKg);
                saleableTotal = checked(saleableTotal + saleable);
                grossRaw = checked(grossRaw + amount);
                lines.Add(new SalesInvoiceLineCalculation
                {
                    AllocatedWeightKg = line.AllocatedWeightKg,
                    LossPercent = line.LossPercent,
                    PercentageLossKg = percentageLoss,
                    AdditionalLossKg = line.AdditionalLossKg,
                    SaleableWeightKg = saleable,
                    SaleRateRialPerKg = line.SaleRateRialPerKg,
                    RawAmountRial = amount
                });
            }

            if (allocated > input.SourceOutboundNetWeightKg)
                throw new InvalidOperationException("Allocated product weight cannot exceed the source outbound ticket weight.");

            decimal commissionRaw;
            switch (input.CommissionMode)
            {
                case InvoiceAdjustmentMode.FixedRial:
                    commissionRaw = input.CommissionFixedRial;
                    break;
                case InvoiceAdjustmentMode.Percentage:
                    if (input.CommissionPercent < 0m || input.CommissionPercent > 100m)
                        throw new ArgumentOutOfRangeException(nameof(input.CommissionPercent));
                    commissionRaw = checked(grossRaw * input.CommissionPercent / 100m);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(input.CommissionMode));
            }

            decimal systemNetRaw = checked(grossRaw - commissionRaw - input.FreightRial - input.OtherDeductionsRial);
            if (systemNetRaw < 0m)
                throw new InvalidOperationException("Commission and deductions cannot make seller system net negative.");

            long systemNet = MoneyMath.RoundFinalRial(systemNetRaw);
            long? variance = input.SellerDeclaredNetRial.HasValue
                ? (long?)(input.SellerDeclaredNetRial.Value - systemNet) : null;
            decimal? variancePercent = variance.HasValue
                ? (decimal?)(Math.Abs((decimal)variance.Value) / Math.Max(Math.Abs((decimal)systemNet), 1m) * 100m) : null;
            bool warning = variance.HasValue && variance.Value != 0L;
            bool managerReview = false;
            if (warning)
            {
                if (!input.VarianceWarningThresholdRial.HasValue && !input.VarianceWarningThresholdPercent.HasValue)
                    managerReview = true;
                else
                {
                    bool amountExceeded = input.VarianceWarningThresholdRial.HasValue
                        && Math.Abs((decimal)variance.Value) > input.VarianceWarningThresholdRial.Value;
                    bool percentExceeded = input.VarianceWarningThresholdPercent.HasValue
                        && variancePercent.Value > input.VarianceWarningThresholdPercent.Value;
                    managerReview = amountExceeded || percentExceeded;
                }
            }

            long finalNet = input.AgreedNetRial ?? systemNet;
            return new SalesInvoiceCalculation
            {
                Lines = lines,
                AllocatedWeightKg = allocated,
                UnallocatedWeightKg = input.SourceOutboundNetWeightKg - allocated,
                AdditionalLossKg = additionalLossTotal,
                PercentageLossKg = percentageLossTotal,
                SaleableWeightKg = saleableTotal,
                GrossSalesRawRial = grossRaw,
                GrossSalesRial = MoneyMath.RoundFinalRial(grossRaw),
                CommissionRawRial = commissionRaw,
                CommissionRial = MoneyMath.RoundFinalRial(commissionRaw),
                FreightRial = input.FreightRial,
                OtherDeductionsRial = input.OtherDeductionsRial,
                SystemNetRawRial = systemNetRaw,
                SystemNetRial = systemNet,
                SellerDeclaredNetRial = input.SellerDeclaredNetRial,
                VarianceRial = variance,
                VariancePercent = variancePercent,
                HasVarianceWarning = warning,
                RequiresManagerReview = managerReview,
                AgreedNetRial = input.AgreedNetRial,
                FinalNetRial = finalNet,
                AgreementDifferenceRial = input.AgreedNetRial.HasValue ? input.AgreedNetRial.Value - systemNet : 0L
            };
        }

        private static void ValidateNonNegative(long value, string parameterName)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}