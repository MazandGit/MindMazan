using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Approved weigh-ticket source row available for purchase or seller invoicing.</summary>
    public sealed class InvoiceWeighTicketRow
    {
        /// <summary>Gets or sets the source document identifier.</summary>
        public int DocumentId { get; set; }
        /// <summary>Gets or sets the source document number.</summary>
        public string DocumentNo { get; set; }
        /// <summary>Gets or sets the source date.</summary>
        public string DocumentDate { get; set; }
        /// <summary>Gets or sets the party identifier.</summary>
        public int PartyId { get; set; }
        /// <summary>Gets or sets the party display name.</summary>
        public string PartyName { get; set; }
        /// <summary>Gets or sets the product identifier.</summary>
        public int ProductId { get; set; }
        /// <summary>Gets or sets the product display name.</summary>
        public string ProductName { get; set; }
        /// <summary>Gets or sets the vehicle number.</summary>
        public string VehicleNo { get; set; }
        /// <summary>Gets or sets the driver name.</summary>
        public string DriverName { get; set; }
        /// <summary>Gets or sets gross weight in kilograms.</summary>
        public decimal GrossKg { get; set; }
        /// <summary>Gets or sets tare weight in kilograms.</summary>
        public decimal TareKg { get; set; }
        /// <summary>Gets or sets approved net weight in kilograms.</summary>
        public decimal NetKg { get; set; }
        /// <summary>Gets or sets the operational direction.</summary>
        public string Direction { get; set; }
    }

    /// <summary>One selected inbound ticket and its purchase terms.</summary>
    public sealed class PurchaseInvoiceDraftLineCommand
    {
        /// <summary>Gets or sets the selected inbound weigh-ticket document identifier.</summary>
        public int WeighTicketDocumentId { get; set; }
        /// <summary>Gets or sets negotiated percentage loss.</summary>
        public decimal LossPercent { get; set; }
        /// <summary>Gets or sets additional waste in kilograms.</summary>
        public decimal WasteKg { get; set; }
        /// <summary>Gets or sets purchase rate per payable kilogram in Rial.</summary>
        public decimal PurchaseRateRialPerKg { get; set; }
    }

    /// <summary>Complete draft purchase invoice command.</summary>
    public sealed class PurchaseInvoiceDraftCommand
    {
        /// <summary>Gets or sets the supplier party identifier.</summary>
        public int PartyId { get; set; }
        /// <summary>Gets or sets invoice date.</summary>
        public DateTime InvoiceDate { get; set; }
        /// <summary>Gets or sets selected ticket lines.</summary>
        public IList<PurchaseInvoiceDraftLineCommand> Lines { get; set; }
        /// <summary>Gets or sets discount mode and value.</summary>
        public InvoiceAdjustmentInput Discount { get; set; }
        /// <summary>Gets or sets VAT mode and value.</summary>
        public InvoiceAdjustmentInput ValueAddedTax { get; set; }
        /// <summary>Gets or sets the explicitly confirmed VAT taxable base for percentage VAT.</summary>
        public long? VatTaxableBaseRial { get; set; }
        /// <summary>Gets or sets freight in Rial.</summary>
        public long FreightRial { get; set; }
        /// <summary>Gets or sets purchase commission in Rial.</summary>
        public long CommissionRial { get; set; }
        /// <summary>Gets or sets additional costs in Rial.</summary>
        public long AdditionalCostsRial { get; set; }
        /// <summary>Gets or sets optional agreed final amount in Rial.</summary>
        public long? AgreedFinalRial { get; set; }
        /// <summary>Gets or sets the reason for an agreed amount that differs from system calculation.</summary>
        public string AgreementReason { get; set; }
        /// <summary>Gets or sets explanatory notes.</summary>
        public string Notes { get; set; }
    }

    /// <summary>One product/grade split line for a seller invoice.</summary>
    public sealed class SalesInvoiceDraftLineCommand
    {
        /// <summary>Gets or sets product identifier.</summary>
        public int ProductId { get; set; }
        /// <summary>Gets or sets optional grade or size label.</summary>
        public string GradeSnapshot { get; set; }
        /// <summary>Gets or sets weight allocated from the single outbound ticket.</summary>
        public decimal AllocatedWeightKg { get; set; }
        /// <summary>Gets or sets line loss percentage.</summary>
        public decimal LossPercent { get; set; }
        /// <summary>Gets or sets additional line loss in kilograms.</summary>
        public decimal AdditionalLossKg { get; set; }
        /// <summary>Gets or sets sale rate per saleable kilogram in Rial.</summary>
        public decimal SaleRateRialPerKg { get; set; }
        /// <summary>Gets or sets line notes.</summary>
        public string Notes { get; set; }
    }

    /// <summary>Complete draft seller invoice command, linked to exactly one outbound ticket.</summary>
    public sealed class SalesInvoiceDraftCommand
    {
        /// <summary>Gets or sets seller party identifier.</summary>
        public int PartyId { get; set; }
        /// <summary>Gets or sets the single outbound weigh-ticket document identifier.</summary>
        public int OutboundWeighTicketDocumentId { get; set; }
        /// <summary>Gets or sets invoice date.</summary>
        public DateTime InvoiceDate { get; set; }
        /// <summary>Gets or sets product split lines.</summary>
        public IList<SalesInvoiceDraftLineCommand> Lines { get; set; }
        /// <summary>Gets or sets commission calculation mode.</summary>
        public InvoiceAdjustmentMode CommissionMode { get; set; }
        /// <summary>Gets or sets global commission percentage.</summary>
        public decimal CommissionPercent { get; set; }
        /// <summary>Gets or sets fixed global commission in Rial.</summary>
        public long CommissionFixedRial { get; set; }
        /// <summary>Gets or sets freight deducted from seller net.</summary>
        public long FreightRial { get; set; }
        /// <summary>Gets or sets other seller deductions.</summary>
        public long OtherDeductionsRial { get; set; }
        /// <summary>Gets or sets seller-declared net amount.</summary>
        public long? SellerDeclaredNetRial { get; set; }
        /// <summary>Gets or sets amount variance threshold.</summary>
        public long? VarianceWarningThresholdRial { get; set; }
        /// <summary>Gets or sets percentage variance threshold.</summary>
        public decimal? VarianceWarningThresholdPercent { get; set; }
        /// <summary>Gets or sets an agreed net amount requiring manager review when different.</summary>
        public long? AgreedNetRial { get; set; }
        /// <summary>Gets or sets reason for variance or agreed adjustment.</summary>
        public string VarianceReason { get; set; }
        /// <summary>Gets or sets explanatory notes.</summary>
        public string Notes { get; set; }
    }

    /// <summary>Identifier and number returned after creating a draft invoice.</summary>
    public sealed class InvoiceCreateResult
    {
        /// <summary>Gets or sets invoice document identifier.</summary>
        public int DocumentId { get; set; }
        /// <summary>Gets or sets invoice number.</summary>
        public string InvoiceNo { get; set; }
        /// <summary>Gets or sets calculated purchase invoice details.</summary>
        public PurchaseInvoiceDetailedCalculation PurchaseCalculation { get; set; }
        /// <summary>Gets or sets calculated sales invoice details.</summary>
        public SalesInvoiceCalculation SalesCalculation { get; set; }
    }

    /// <summary>Atomic creation, submission and manager approval for purchase and seller invoice drafts.</summary>
    public static class InvoiceService
    {
        /// <summary>Reads persisted approval state so reopened invoice screens do not rely on local UI flags.</summary>
        public static bool IsInvoiceApproved(int documentId, string invoiceType)
        {
            if (documentId <= 0) return false;
            var type = (invoiceType ?? string.Empty).Trim().ToUpperInvariant();
            string sql;
            if (type == "PURCHASE")
                sql = "SELECT CASE WHEN pi.Status='APPROVED' AND d.Status='APPROVED' THEN 1 ELSE 0 END FROM PurchaseInvoices pi JOIN Documents d ON d.Id=pi.DocumentId WHERE pi.DocumentId=@id";
            else if (type == "SALES")
                sql = "SELECT CASE WHEN si.Status='APPROVED' AND d.Status='APPROVED' THEN 1 ELSE 0 END FROM SalesInvoices si JOIN Documents d ON d.Id=si.DocumentId WHERE si.DocumentId=@id";
            else
                throw new ArgumentException("نوع فاکتور نامعتبر است.", nameof(invoiceType));
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                var value = cmd.ExecuteScalar();
                return value != null && value != DBNull.Value && Convert.ToInt32(value, CultureInfo.InvariantCulture) == 1;
            }
        }

        /// <summary>Lists approved inbound weigh tickets not already linked to an active purchase invoice.</summary>
        public static List<InvoiceWeighTicketRow> GetAvailablePurchaseWeighTickets(int partyId)
        {
            return GetAvailableTickets(partyId, "INBOUND");
        }

        /// <summary>Lists approved outbound weigh tickets not already linked to an active seller invoice.</summary>
        public static List<InvoiceWeighTicketRow> GetAvailableSalesOutboundWeighTickets(int partyId)
        {
            return GetAvailableTickets(partyId, "OUTBOUND");
        }

        private static List<InvoiceWeighTicketRow> GetAvailableTickets(int partyId, string direction)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            var rows = new List<InvoiceWeighTicketRow>();
            string exclusion = direction == "INBOUND"
                ? "NOT EXISTS(SELECT 1 FROM PurchaseInvoiceLineWeighTickets x WHERE x.WeighTicketDocumentId=d.Id AND x.IsActive=1)"
                : "NOT EXISTS(SELECT 1 FROM SalesInvoices x WHERE x.SourceOutboundWeighTicketId=d.Id AND x.Status NOT IN ('REVERSED','VOID'))";
            string sql = @"SELECT d.Id,d.DocumentNo,d.DocumentDate,d.PartyId,p.Name,wt.ProductId,pr.Name,
wt.VehicleNo,wt.DriverName,wt.GrossKg,wt.TareKg,wt.NetKg
FROM WeighTickets wt
JOIN Documents d ON d.Id=wt.DocumentId
JOIN Parties p ON p.Id=d.PartyId
JOIN Products pr ON pr.Id=wt.ProductId
WHERE d.PartyId=@party AND d.Status='APPROVED'
 AND COALESCE(wt.Direction,'UNCLASSIFIED')=@direction AND " + exclusion + @"
ORDER BY d.DocumentDate,d.Id";
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(sql, c))
            {
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        rows.Add(new InvoiceWeighTicketRow
                        {
                            DocumentId = r.GetInt32(0), DocumentNo = r.GetString(1),
                            DocumentDate = DateFormattingService.ToPersianDateTime(r.GetString(2)),
                            PartyId = r.GetInt32(3), PartyName = r.GetString(4),
                            ProductId = r.GetInt32(5), ProductName = r.GetString(6),
                            VehicleNo = r.GetString(7), DriverName = r.GetString(8),
                            GrossKg = ParseDecimal(r.GetString(9)), TareKg = ParseDecimal(r.GetString(10)),
                            NetKg = ParseDecimal(r.GetString(11)), Direction = direction
                        });
            }
            return rows;
        }

        /// <summary>Creates a purchase draft and binds each selected inbound ticket to exactly one invoice line.</summary>
        public static InvoiceCreateResult CreatePurchaseDraft(PurchaseInvoiceDraftCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (command.PartyId <= 0) throw new ArgumentOutOfRangeException(nameof(command.PartyId));
            if (command.Lines == null || command.Lines.Count == 0)
                throw new ArgumentException("حداقل یک قبض باسکول ورودی انتخاب کنید.", nameof(command));
            EnsureSignedIn();

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureActiveParty(c, tx, command.PartyId);
                var sourceRows = new List<SourceTicket>();
                var seen = new HashSet<int>();
                foreach (var line in command.Lines)
                {
                    if (line == null || line.WeighTicketDocumentId <= 0)
                        throw new ArgumentException("ردیف قبض انتخاب‌شده معتبر نیست.");
                    if (!seen.Add(line.WeighTicketDocumentId))
                        throw new InvalidOperationException("یک قبض باسکول بیش از یک بار انتخاب شده است.");
                    sourceRows.Add(LoadEligibleTicket(c, tx, line.WeighTicketDocumentId, command.PartyId, "INBOUND", true));
                }

                var mathInput = new PurchaseInvoiceDetailedInput
                {
                    Lines = command.Lines.Select((x, i) => new PurchaseInvoiceDetailedLineInput
                    {
                        SourceNetWeightKg = sourceRows[i].NetKg,
                        LossPercent = x.LossPercent,
                        WasteKg = x.WasteKg,
                        PurchaseRateRialPerKg = x.PurchaseRateRialPerKg
                    }).ToList(),
                    Discount = command.Discount,
                    ValueAddedTax = command.ValueAddedTax,
                    VatTaxableBaseRial = command.VatTaxableBaseRial,
                    FreightRial = command.FreightRial,
                    CommissionRial = command.CommissionRial,
                    AdditionalCostsRial = command.AdditionalCostsRial,
                    AgreedFinalRial = command.AgreedFinalRial
                };
                var calculation = PurchaseInvoiceDetailedMath.Calculate(mathInput);
                string invoiceNo = NextDocumentNumber(c, tx, "PURCHASE_INVOICE", "PUR");
                int documentId = InsertDocument(c, tx, invoiceNo, "PURCHASE_INVOICE", command.InvoiceDate,
                    command.PartyId, calculation.FinalAmountRial, command.Notes, "CREATE_PURCHASE_DRAFT");

                using (var cmd = new SQLiteCommand(@"INSERT INTO PurchaseInvoices(
DocumentId,InvoiceNo,PartyId,InvoiceDate,Status,BaseAmountRawRial,BaseAmountRial,
DiscountMode,DiscountPercent,DiscountRawRial,DiscountRial,VatMode,VatPercent,VatTaxableBaseRial,VatRawRial,VatRial,
FreightRial,CommissionRial,AdditionalCostsRial,CalculatedFinalRawRial,CalculatedFinalRial,
AgreedFinalRial,FinalAmountRial,AgreementDifferenceRial,AgreementReason,Notes,CreatedBy,CreatedAt)
VALUES(@id,@no,@party,@date,'DRAFT',@baseRaw,@base,@discountMode,@discountPercent,@discountRaw,@discount,
@vatMode,@vatPercent,@vatBase,@vatRaw,@vat,@freight,@commission,@costs,@finalRaw,@calculated,@agreed,@final,@difference,@agreementReason,@notes,@user,@created)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    cmd.Parameters.AddWithValue("@no", invoiceNo);
                    cmd.Parameters.AddWithValue("@party", command.PartyId);
                    cmd.Parameters.AddWithValue("@date", command.InvoiceDate.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@baseRaw", Invariant(calculation.BaseAmountRawRial));
                    cmd.Parameters.AddWithValue("@base", calculation.BaseAmountRial);
                    cmd.Parameters.AddWithValue("@discountMode", ModeValue(command.Discount));
                    cmd.Parameters.AddWithValue("@discountPercent", PercentValue(command.Discount));
                    cmd.Parameters.AddWithValue("@discountRaw", Invariant(calculation.DiscountRawRial));
                    cmd.Parameters.AddWithValue("@discount", calculation.DiscountRial);
                    cmd.Parameters.AddWithValue("@vatMode", ModeValue(command.ValueAddedTax));
                    cmd.Parameters.AddWithValue("@vatPercent", PercentValue(command.ValueAddedTax));
                    cmd.Parameters.AddWithValue("@vatBase", command.VatTaxableBaseRial.HasValue ? (object)command.VatTaxableBaseRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@vatRaw", Invariant(calculation.VatRawRial));
                    cmd.Parameters.AddWithValue("@vat", calculation.VatRial);
                    cmd.Parameters.AddWithValue("@freight", calculation.FreightRial);
                    cmd.Parameters.AddWithValue("@commission", calculation.CommissionRial);
                    cmd.Parameters.AddWithValue("@costs", calculation.AdditionalCostsRial);
                    cmd.Parameters.AddWithValue("@finalRaw", Invariant(calculation.CalculatedFinalRawRial));
                    cmd.Parameters.AddWithValue("@calculated", calculation.CalculatedFinalRial);
                    cmd.Parameters.AddWithValue("@agreed", command.AgreedFinalRial.HasValue ? (object)command.AgreedFinalRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@final", calculation.FinalAmountRial);
                    cmd.Parameters.AddWithValue("@difference", calculation.AgreementDifferenceRial);
                    cmd.Parameters.AddWithValue("@agreementReason", command.AgreementReason ?? "");
                    cmd.Parameters.AddWithValue("@notes", command.Notes ?? "");
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }

                for (int i = 0; i < command.Lines.Count; i++)
                {
                    var source = sourceRows[i];
                    var inputLine = command.Lines[i];
                    var calc = calculation.Lines[i];
                    using (var cmd = new SQLiteCommand(@"INSERT INTO PurchaseInvoiceLines(
InvoiceDocumentId,ProductId,ProductNameSnapshot,SourceNetWeightKg,LossPercent,PercentageLossKg,WasteKg,
PayableWeightKg,PurchaseRateRialPerKg,RawAmountRial,LineAmountRial,SortOrder)
VALUES(@invoice,@product,@name,@source,@loss,@percentageLoss,@waste,@payable,@rate,@raw,@amount,@order)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@invoice", documentId);
                        cmd.Parameters.AddWithValue("@product", source.ProductId);
                        cmd.Parameters.AddWithValue("@name", source.ProductName);
                        cmd.Parameters.AddWithValue("@source", Invariant(calc.SourceNetWeightKg));
                        cmd.Parameters.AddWithValue("@loss", Invariant(calc.LossPercent));
                        cmd.Parameters.AddWithValue("@percentageLoss", Invariant(calc.PercentageLossKg));
                        cmd.Parameters.AddWithValue("@waste", Invariant(calc.WasteKg));
                        cmd.Parameters.AddWithValue("@payable", Invariant(calc.PayableWeightKg));
                        cmd.Parameters.AddWithValue("@rate", Invariant(calc.PurchaseRateRialPerKg));
                        cmd.Parameters.AddWithValue("@raw", Invariant(calc.RawAmountRial));
                        cmd.Parameters.AddWithValue("@amount", MoneyMath.RoundFinalRial(calc.RawAmountRial));
                        cmd.Parameters.AddWithValue("@order", i);
                        cmd.ExecuteNonQuery();
                    }
                    int lineId;
                    using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                        lineId = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                    using (var cmd = new SQLiteCommand(@"INSERT INTO PurchaseInvoiceLineWeighTickets(InvoiceLineId,WeighTicketDocumentId,IsActive)
VALUES(@line,@ticket,1)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@line", lineId);
                        cmd.Parameters.AddWithValue("@ticket", source.DocumentId);
                        cmd.ExecuteNonQuery();
                    }
                }

                WriteAudit(c, tx, "CREATE_DRAFT", "PurchaseInvoice", documentId, invoiceNo);
                tx.Commit();
                return new InvoiceCreateResult { DocumentId = documentId, InvoiceNo = invoiceNo, PurchaseCalculation = calculation };
            }
        }

        /// <summary>Creates a seller draft linked to one and only one approved outbound ticket.</summary>
        public static InvoiceCreateResult CreateSalesDraft(SalesInvoiceDraftCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (command.PartyId <= 0 || command.OutboundWeighTicketDocumentId <= 0)
                throw new ArgumentException("بارفروش و شناسه خروجی باسکول الزامی است.");
            if (command.Lines == null || command.Lines.Count == 0)
                throw new ArgumentException("حداقل یک ریزمحصول برای فاکتور فروش ثبت کنید.");
            EnsureSignedIn();

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureActiveParty(c, tx, command.PartyId);
                var source = LoadEligibleTicket(c, tx, command.OutboundWeighTicketDocumentId, command.PartyId, "OUTBOUND", false);
                var mathInput = new SalesInvoiceInput
                {
                    SourceOutboundNetWeightKg = source.NetKg,
                    Lines = command.Lines.Select(x => new SalesInvoiceLineInput
                    {
                        AllocatedWeightKg = x.AllocatedWeightKg,
                        LossPercent = x.LossPercent,
                        AdditionalLossKg = x.AdditionalLossKg,
                        SaleRateRialPerKg = x.SaleRateRialPerKg
                    }).ToList(),
                    CommissionMode = command.CommissionMode,
                    CommissionPercent = command.CommissionPercent,
                    CommissionFixedRial = command.CommissionFixedRial,
                    FreightRial = command.FreightRial,
                    OtherDeductionsRial = command.OtherDeductionsRial,
                    SellerDeclaredNetRial = command.SellerDeclaredNetRial,
                    VarianceWarningThresholdRial = command.VarianceWarningThresholdRial,
                    VarianceWarningThresholdPercent = command.VarianceWarningThresholdPercent,
                    AgreedNetRial = command.AgreedNetRial
                };
                var calculation = SalesInvoiceMath.Calculate(mathInput);
                if (calculation.UnallocatedWeightKg > 0m && string.IsNullOrWhiteSpace(command.VarianceReason))
                    throw new InvalidOperationException("برای وزن تخصیص‌نیافته خروجی، ثبت علت یا توضیح پیش از ذخیره پیش‌نویس الزامی است.");
                string invoiceNo = NextDocumentNumber(c, tx, "SALES_INVOICE", "SAL");
                int documentId = InsertDocument(c, tx, invoiceNo, "SALES_INVOICE", command.InvoiceDate,
                    command.PartyId, calculation.FinalNetRial, command.Notes, "CREATE_SALES_DRAFT");

                using (var cmd = new SQLiteCommand(@"INSERT INTO SalesInvoices(
DocumentId,InvoiceNo,PartyId,SourceOutboundWeighTicketId,SourceOutboundNetWeightKg,
AllocatedWeightKg,UnallocatedWeightKg,Status,GrossSalesRawRial,GrossSalesRial,
CommissionMode,CommissionPercent,CommissionRawRial,CommissionRial,FreightRial,OtherDeductionsRial,
SystemNetRawRial,SystemNetRial,SellerDeclaredNetRial,VarianceRial,VariancePercent,
VarianceThresholdRial,VarianceThresholdPercent,VarianceReason,AgreedNetRial,FinalNetRial,
AgreementDifferenceRial,Notes,CreatedBy,CreatedAt)
VALUES(@id,@no,@party,@ticket,@source,@allocated,@unallocated,'DRAFT',@grossRaw,@gross,
@commissionMode,@commissionPercent,@commissionRaw,@commission,@freight,@deductions,
@systemRaw,@system,@declared,@variance,@variancePercent,@thresholdRial,@thresholdPercent,@varianceReason,
@agreed,@final,@difference,@notes,@user,@created)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    cmd.Parameters.AddWithValue("@no", invoiceNo);
                    cmd.Parameters.AddWithValue("@party", command.PartyId);
                    cmd.Parameters.AddWithValue("@ticket", source.DocumentId);
                    cmd.Parameters.AddWithValue("@source", source.NetKgText);
                    cmd.Parameters.AddWithValue("@allocated", Invariant(calculation.AllocatedWeightKg));
                    cmd.Parameters.AddWithValue("@unallocated", Invariant(calculation.UnallocatedWeightKg));
                    cmd.Parameters.AddWithValue("@grossRaw", Invariant(calculation.GrossSalesRawRial));
                    cmd.Parameters.AddWithValue("@gross", calculation.GrossSalesRial);
                    cmd.Parameters.AddWithValue("@commissionMode", command.CommissionMode.ToString());
                    cmd.Parameters.AddWithValue("@commissionPercent", command.CommissionMode == InvoiceAdjustmentMode.Percentage ? (object)Invariant(command.CommissionPercent) : DBNull.Value);
                    cmd.Parameters.AddWithValue("@commissionRaw", Invariant(calculation.CommissionRawRial));
                    cmd.Parameters.AddWithValue("@commission", calculation.CommissionRial);
                    cmd.Parameters.AddWithValue("@freight", calculation.FreightRial);
                    cmd.Parameters.AddWithValue("@deductions", calculation.OtherDeductionsRial);
                    cmd.Parameters.AddWithValue("@systemRaw", Invariant(calculation.SystemNetRawRial));
                    cmd.Parameters.AddWithValue("@system", calculation.SystemNetRial);
                    cmd.Parameters.AddWithValue("@declared", command.SellerDeclaredNetRial.HasValue ? (object)command.SellerDeclaredNetRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@variance", calculation.VarianceRial.HasValue ? (object)calculation.VarianceRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@variancePercent", calculation.VariancePercent.HasValue ? (object)Invariant(calculation.VariancePercent.Value) : DBNull.Value);
                    cmd.Parameters.AddWithValue("@thresholdRial", command.VarianceWarningThresholdRial.HasValue ? (object)command.VarianceWarningThresholdRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@thresholdPercent", command.VarianceWarningThresholdPercent.HasValue ? (object)Invariant(command.VarianceWarningThresholdPercent.Value) : DBNull.Value);
                    cmd.Parameters.AddWithValue("@varianceReason", command.VarianceReason ?? "");
                    cmd.Parameters.AddWithValue("@agreed", command.AgreedNetRial.HasValue ? (object)command.AgreedNetRial.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@final", calculation.FinalNetRial);
                    cmd.Parameters.AddWithValue("@difference", calculation.AgreementDifferenceRial);
                    cmd.Parameters.AddWithValue("@notes", command.Notes ?? "");
                    cmd.Parameters.AddWithValue("@user", Session.UserId);
                    cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.ExecuteNonQuery();
                }

                for (int i = 0; i < command.Lines.Count; i++)
                {
                    var inputLine = command.Lines[i];
                    var calc = calculation.Lines[i];
                    string productName = GetProductName(c, tx, inputLine.ProductId);
                    using (var cmd = new SQLiteCommand(@"INSERT INTO SalesInvoiceLines(
InvoiceDocumentId,ProductId,ProductNameSnapshot,GradeSnapshot,AllocatedWeightKg,LossPercent,PercentageLossKg,
AdditionalLossKg,SaleableWeightKg,SaleRateRialPerKg,RawAmountRial,LineAmountRial,SortOrder,Notes)
VALUES(@invoice,@product,@name,@grade,@allocated,@loss,@percentageLoss,@additionalLoss,@saleable,@rate,@raw,@amount,@order,@notes)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@invoice", documentId);
                        cmd.Parameters.AddWithValue("@product", inputLine.ProductId);
                        cmd.Parameters.AddWithValue("@name", productName);
                        cmd.Parameters.AddWithValue("@grade", inputLine.GradeSnapshot ?? "");
                        cmd.Parameters.AddWithValue("@allocated", Invariant(calc.AllocatedWeightKg));
                        cmd.Parameters.AddWithValue("@loss", Invariant(calc.LossPercent));
                        cmd.Parameters.AddWithValue("@percentageLoss", Invariant(calc.PercentageLossKg));
                        cmd.Parameters.AddWithValue("@additionalLoss", Invariant(calc.AdditionalLossKg));
                        cmd.Parameters.AddWithValue("@saleable", Invariant(calc.SaleableWeightKg));
                        cmd.Parameters.AddWithValue("@rate", Invariant(calc.SaleRateRialPerKg));
                        cmd.Parameters.AddWithValue("@raw", Invariant(calc.RawAmountRial));
                        cmd.Parameters.AddWithValue("@amount", MoneyMath.RoundFinalRial(calc.RawAmountRial));
                        cmd.Parameters.AddWithValue("@order", i);
                        cmd.Parameters.AddWithValue("@notes", inputLine.Notes ?? "");
                        cmd.ExecuteNonQuery();
                    }
                }

                WriteAudit(c, tx, "CREATE_DRAFT", "SalesInvoice", documentId, invoiceNo);
                tx.Commit();
                return new InvoiceCreateResult { DocumentId = documentId, InvoiceNo = invoiceNo, SalesCalculation = calculation };
            }
        }

        /// <summary>Moves a purchase draft into manager review without posting inventory or general-ledger entries.</summary>
        public static void SubmitPurchaseDraft(int documentId)
        {
            SetDraftStatus(documentId, "PurchaseInvoices", "PURCHASE_INVOICE");
        }

        /// <summary>Moves a sales draft into manager review without posting inventory or general-ledger entries.</summary>
        public static void SubmitSalesDraft(int documentId)
        {
            SetDraftStatus(documentId, "SalesInvoices", "SALES_INVOICE");
        }

        /// <summary>Manager approval for a purchase invoice. This does not claim general-ledger posting.</summary>
        public static void ApprovePurchaseInvoice(int documentId)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT AgreementDifferenceRial,AgreementReason FROM PurchaseInvoices WHERE DocumentId=@id", c))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("فاکتور خرید پیدا نشد.");
                    if (r.GetInt64(0) != 0 && string.IsNullOrWhiteSpace(r.GetString(1)))
                        throw new InvalidOperationException("برای مبلغ توافقی متفاوت از محاسبه سیستم، علت توافق الزامی است.");
                }
            }
            ApproveInvoice(documentId, "PurchaseInvoices", "PurchaseInvoice");
        }

        /// <summary>Manager approval for a seller invoice. This does not claim inventory or general-ledger posting.</summary>
        public static void ApproveSalesInvoice(int documentId)
        {
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT VarianceRial,VarianceReason,AgreementDifferenceRial,UnallocatedWeightKg FROM SalesInvoices WHERE DocumentId=@id", c))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("فاکتور فروش پیدا نشد.");
                    bool hasVariance = !r.IsDBNull(0) && r.GetInt64(0) != 0;
                    bool hasAgreementDifference = !r.IsDBNull(2) && r.GetInt64(2) != 0;
                    bool hasUnallocatedWeight = !r.IsDBNull(3) && decimal.Parse(r.GetString(3), NumberStyles.Number, CultureInfo.InvariantCulture) > 0m;
                    if ((hasVariance || hasAgreementDifference || hasUnallocatedWeight)
                        && (r.IsDBNull(1) || string.IsNullOrWhiteSpace(r.GetString(1))))
                        throw new InvalidOperationException("برای تأیید مغایرت مبلغی، صافی توافقی یا وزن تخصیص‌نیافته، علت ثبت‌شده الزامی است.");
                }
            }
            ApproveInvoice(documentId, "SalesInvoices", "SalesInvoice");
        }

        private static void SetDraftStatus(int documentId, string table, string type)
        {
            if (documentId <= 0) throw new ArgumentOutOfRangeException(nameof(documentId));
            EnsureSignedIn();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("UPDATE " + table + " SET Status='REVIEW' WHERE DocumentId=@id AND Status='DRAFT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("پیش‌نویس پیدا نشد یا قبلاً ارسال شده است.");
                }
                using (var cmd = new SQLiteCommand("UPDATE Documents SET Status='REVIEW' WHERE Id=@id AND DocumentType=@type AND Status='DRAFT'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", documentId);
                    cmd.Parameters.AddWithValue("@type", type);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("وضعیت سند عمومی با پیش‌نویس هماهنگ نیست.");
                }
                WriteAudit(c, tx, "SUBMIT_REVIEW", table, documentId, "Submitted for manager review");
                tx.Commit();
            }
        }

        private static void ApproveInvoice(int documentId, string table, string entity)
        {
            if (!IsManager()) throw new UnauthorizedAccessException("تأیید فاکتور فقط با مدیر یا مدیر اصلی مجاز است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("UPDATE " + table + " SET Status='APPROVED',ApprovedBy=@u,ApprovedAt=@t WHERE DocumentId=@id AND Status='REVIEW'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("فاکتور در صف بررسی نیست.");
                }
                using (var cmd = new SQLiteCommand("UPDATE Documents SET Status='APPROVED',ApprovedBy=@u,ApprovedAt=@t WHERE Id=@id AND Status='REVIEW'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@id", documentId);
                    if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("سند عمومی فاکتور در صف بررسی نیست.");
                }
                WriteAudit(c, tx, "APPROVE", entity, documentId, "Manager approval; no GL or stock posting");
                tx.Commit();
            }
        }

        private static List<InvoiceWeighTicketRow> Empty() { return new List<InvoiceWeighTicketRow>(); }

        private sealed class SourceTicket
        {
            public int DocumentId;
            public int ProductId;
            public string ProductName;
            public decimal NetKg;
            public string NetKgText;
        }

        private static SourceTicket LoadEligibleTicket(SQLiteConnection c, SQLiteTransaction tx, int documentId,
            int partyId, string direction, bool purchase)
        {
            SourceTicket result;
            using (var cmd = new SQLiteCommand(@"SELECT wt.DocumentId,wt.ProductId,pr.Name,wt.NetKg
FROM WeighTickets wt JOIN Documents d ON d.Id=wt.DocumentId
JOIN Products pr ON pr.Id=wt.ProductId
WHERE wt.DocumentId=@id AND d.PartyId=@party AND d.Status='APPROVED'
AND COALESCE(wt.Direction,'UNCLASSIFIED')=@direction", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", documentId);
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@direction", direction);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidOperationException("قبض باسکول انتخاب‌شده تأییدشده، متعلق به همین طرف حساب یا دارای جهت صحیح نیست.");
                    result = new SourceTicket
                    {
                        DocumentId = r.GetInt32(0), ProductId = r.GetInt32(1),
                        ProductName = r.GetString(2), NetKgText = r.GetString(3),
                        NetKg = ParseDecimal(r.GetString(3))
                    };
                }
            }

            // Close the source reader before issuing the uniqueness check on the same SQLite connection.
            if (purchase)
            {
                using (var check = new SQLiteCommand(@"SELECT COUNT(*) FROM PurchaseInvoiceLineWeighTickets
WHERE WeighTicketDocumentId=@id AND IsActive=1", c, tx))
                {
                    check.Parameters.AddWithValue("@id", documentId);
                    if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
                        throw new InvalidOperationException("این قبض قبلاً به فاکتور خرید فعال متصل شده است.");
                }
            }
            else
            {
                using (var check = new SQLiteCommand(@"SELECT COUNT(*) FROM SalesInvoices
WHERE SourceOutboundWeighTicketId=@id AND Status NOT IN ('REVERSED','VOID')", c, tx))
                {
                    check.Parameters.AddWithValue("@id", documentId);
                    if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
                        throw new InvalidOperationException("این خروجی قبلاً فاکتور فروش فعال دارد.");
                }
            }
            return result;
        }

        private static string GetProductName(SQLiteConnection c, SQLiteTransaction tx, int productId)
        {
            using (var cmd = new SQLiteCommand("SELECT Name FROM Products WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", productId);
                var value = cmd.ExecuteScalar();
                if (value == null) throw new InvalidOperationException("محصول ریزفاکتور فروش فعال نیست یا پیدا نشد.");
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        private static void EnsureActiveParty(SQLiteConnection c, SQLiteTransaction tx, int partyId)
        {
            using (var cmd = new SQLiteCommand("SELECT COUNT(*) FROM Parties WHERE Id=@id AND IsActive=1", c, tx))
            {
                cmd.Parameters.AddWithValue("@id", partyId);
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidOperationException("طرف حساب فعال پیدا نشد.");
            }
        }

        private static int InsertDocument(SQLiteConnection c, SQLiteTransaction tx, string number, string type,
            DateTime date, int partyId, long amount, string notes, string auditAction)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO Documents(
DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'DRAFT',@party,@amount,@notes,@user,@created,@key)", c, tx))
            {
                cmd.Parameters.AddWithValue("@no", number);
                cmd.Parameters.AddWithValue("@type", type);
                cmd.Parameters.AddWithValue("@date", date.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party", partyId);
                cmd.Parameters.AddWithValue("@amount", amount);
                cmd.Parameters.AddWithValue("@notes", notes ?? "");
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@key", Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            using (var cmd = new SQLiteCommand("SELECT last_insert_rowid()", c, tx))
                return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static string NextDocumentNumber(SQLiteConnection c, SQLiteTransaction tx, string sequenceType, string prefix)
        {
            int year = new PersianCalendar().GetYear(DateTime.Now);
            string key = "DOC:" + sequenceType + ":" + year.ToString(CultureInfo.InvariantCulture);
            using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            using (var cmd = new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); cmd.ExecuteNonQuery(); }
            long seq;
            using (var cmd = new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k", c, tx))
            { cmd.Parameters.AddWithValue("@k", key); seq = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
            return prefix + "-" + year.ToString(CultureInfo.InvariantCulture) + "-" + seq.ToString("D6", CultureInfo.InvariantCulture);
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, string action, string entity, int id, string detail)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,@e,@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId);
                cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@e", entity);
                cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@d", detail ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        private static bool IsManager()
        {
            return Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureSignedIn()
        {
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربر معتبر نیست.");
        }

        private static string ModeValue(InvoiceAdjustmentInput value)
        {
            return value == null ? null : value.Mode.ToString();
        }

        private static object PercentValue(InvoiceAdjustmentInput value)
        {
            return value != null && value.Mode == InvoiceAdjustmentMode.Percentage
                ? (object)Invariant(value.Percent) : DBNull.Value;
        }

        private static string Invariant(decimal value) { return value.ToString(CultureInfo.InvariantCulture); }
        private static decimal ParseDecimal(string value) { return decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture); }
    }
}