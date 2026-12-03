using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public class InvoiceSourceRow
    {
        public long OperationId { get; set; }
        public string DocumentNo { get; set; }
        public int PartyId { get; set; }
        public string PartyName { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public decimal NetKg { get; set; }
        public int BasketCount { get; set; }
        public string OperationDate { get; set; }
    }

    public sealed class PurchaseInvoiceLineInput
    {
        public long OperationId { get; set; }
        public decimal AllocatedKg { get; set; }
        public decimal BasketUnitKg { get; set; }
        public bool DeductBasketWeight { get; set; }
        public decimal LossPercent { get; set; }
        public decimal WastePercent { get; set; }
        public long UnitPriceRial { get; set; }
    }

    public sealed class SaleChargeInput
    {
        public string ChargeType { get; set; }
        public string Treatment { get; set; }
        public int ExpenseCategoryId { get; set; }
        public int? PayeePartyId { get; set; }
        public long AmountRial { get; set; }
        public string Description { get; set; }
        public string CostCenterCode { get; set; }
    }

    public sealed class InvoiceCreationResult
    {
        public int DocumentId { get; set; }
        public string DocumentNo { get; set; }
        public long AmountRial { get; set; }
        public long SystemAmountRial { get; set; }
        public long VarianceRial { get; set; }
    }

    /// <summary>Creates REVIEW invoices from approved weighbridge sources. No ledger or stock effect occurs here.</summary>
    public static class InvoiceService
    {
        public static IList<InvoiceSourceRow> GetUninvoicedInbound(int partyId)
        {
            return GetUninvoicedSources(partyId, "IN");
        }

        public static IList<InvoiceSourceRow> GetUninvoicedOutbound(int partyId)
        {
            return GetUninvoicedSources(partyId, "OUT");
        }

        private static IList<InvoiceSourceRow> GetUninvoicedSources(int partyId, string direction)
        {
            var rows = new List<InvoiceSourceRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT w.Id,d.DocumentNo,w.PartyId,p.Name,w.ProductId,pr.Name,
CAST(w.NetWeightKg AS TEXT),w.BasketCount,d.DocumentDate
FROM WeighbridgeOperations w
JOIN Documents d ON d.Id=w.SourceDocumentId
JOIN Parties p ON p.Id=w.PartyId
JOIN Products pr ON pr.Id=w.ProductId
LEFT JOIN PurchaseInvoiceSources pis ON pis.WeighbridgeOperationId=w.Id
LEFT JOIN SaleInvoices si ON si.WeighbridgeExitOperationId=w.Id
WHERE w.Direction=@direction AND w.PartyId=@party AND w.Status='APPROVED'
AND ((@direction='IN' AND pis.Id IS NULL) OR (@direction='OUT' AND si.Id IS NULL))
ORDER BY d.DocumentDate,w.Id", c))
            {
                cmd.Parameters.AddWithValue("@direction", direction); cmd.Parameters.AddWithValue("@party", partyId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new InvoiceSourceRow {
                        OperationId=r.GetInt64(0), DocumentNo=r.GetString(1), PartyId=r.GetInt32(2), PartyName=r.GetString(3),
                        ProductId=r.GetInt32(4), ProductName=r.GetString(5),
                        NetKg=decimal.Parse(r.GetString(6), CultureInfo.InvariantCulture), BasketCount=r.GetInt32(7),
                        OperationDate=DateFormattingService.ToPersianDateTime(r.GetString(8))
                    });
            }
            return rows;
        }

        public static InvoiceCreationResult CreatePurchase(int partyId, DateTime date, IList<PurchaseInvoiceLineInput> lines,
            long discountRial, long vatRial, long otherAdjustmentsRial, string physicalInvoiceNo, string notes)
        {
            if (partyId <= 0 || lines == null || lines.Count == 0) throw new ArgumentException("طرف حساب و حداقل یک قبض ورودی الزامی است.");
            if (discountRial < 0 || vatRial < 0 || otherAdjustmentsRial < 0) throw new ArgumentException("مبالغ تعدیل نباید منفی باشند.");
            var duplicateIds = lines.GroupBy(x => x.OperationId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicateIds.Count > 0) throw new InvalidOperationException("یک قبض بیش از یک بار انتخاب شده است.");
            long subtotal = 0;
            var calculated = new List<Tuple<PurchaseInvoiceLineInput, decimal, decimal, long>>();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                int year = new PersianCalendar().GetYear(date);
                string docNo = NextDocumentNo(c, tx, "PURCHASE_INVOICE", year);
                foreach (var line in lines)
                {
                    if (line.OperationId <= 0 || line.AllocatedKg <= 0m || line.BasketUnitKg < 0m ||
                        line.LossPercent < 0m || line.LossPercent > 100m || line.WastePercent < 0m || line.WastePercent > 100m ||
                        line.LossPercent + line.WastePercent > 100m || line.UnitPriceRial <= 0)
                        throw new ArgumentException("مقادیر ردیف خرید نامعتبر است.");
                    decimal sourceKg; int sourceParty; int productId; int basketCount; string status; string direction;
                    using (var cmd = new SQLiteCommand(@"SELECT CAST(NetWeightKg AS TEXT),PartyId,ProductId,BasketCount,Status,Direction
FROM WeighbridgeOperations WHERE Id=@id", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", line.OperationId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read()) throw new InvalidOperationException("قبض باسکول انتخاب‌شده وجود ندارد.");
                            sourceKg=decimal.Parse(r.GetString(0),CultureInfo.InvariantCulture); sourceParty=r.GetInt32(1);
                            productId=r.GetInt32(2); basketCount=r.GetInt32(3); status=r.GetString(4); direction=r.GetString(5);
                        }
                    }
                    if (sourceParty != partyId || status != "APPROVED" || direction != "IN")
                        throw new InvalidOperationException("فقط قبض ورودی تأییدشده همین طرف حساب قابل فاکتور خرید است.");
                    if (line.AllocatedKg != sourceKg) throw new InvalidOperationException("در این نسخه هر قبض ورودی باید به‌صورت کامل در یک فاکتور تخصیص یابد؛ تخصیص جزئی تا پشتیبانی از تقسیم دقیق سبدها غیرفعال است.");
                    decimal afterBasket = line.AllocatedKg - (line.DeductBasketWeight ? basketCount * line.BasketUnitKg : 0m);
                    if (afterBasket < 0m) throw new InvalidOperationException("وزن کسر سبد از وزن تخصیصی بیشتر است.");
                    decimal payable = afterBasket * (1m - line.LossPercent / 100m) * (1m - line.WastePercent / 100m);
                    long amount = checked((long)decimal.Round(payable * line.UnitPriceRial, 0, MidpointRounding.AwayFromZero));
                    subtotal = checked(subtotal + amount);
                    calculated.Add(Tuple.Create(line, afterBasket, payable, amount));
                }
                long final = checked(subtotal - discountRial + vatRial + otherAdjustmentsRial);
                if (final < 0) throw new InvalidOperationException("مبلغ نهایی فاکتور نمی‌تواند منفی باشد.");
                int docId = InsertDocument(c, tx, docNo, "PURCHASE_INVOICE", date, partyId, final, notes);
                using (var cmd = new SQLiteCommand(@"INSERT INTO PurchaseInvoices
(DocumentId,PartyId,PhysicalInvoiceNo,ContractType,SubtotalRial,DiscountRial,VatRial,OtherAdjustmentsRial,FinalAmountRial,BasketDeductionDefault,CalculationSnapshotJson)
VALUES(@d,@p,@physical,'PURCHASE',@subtotal,@discount,@vat,@other,@final,1,@snapshot)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d",docId); cmd.Parameters.AddWithValue("@p",partyId);
                    cmd.Parameters.AddWithValue("@physical",physicalInvoiceNo ?? "");
                    cmd.Parameters.AddWithValue("@subtotal",subtotal); cmd.Parameters.AddWithValue("@discount",discountRial);
                    cmd.Parameters.AddWithValue("@vat",vatRial); cmd.Parameters.AddWithValue("@other",otherAdjustmentsRial);
                    cmd.Parameters.AddWithValue("@final",final); cmd.Parameters.AddWithValue("@snapshot",BuildPurchaseSnapshot(calculated));
                    cmd.ExecuteNonQuery();
                }
                int purchaseInvoiceId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                int lineNo=0;
                foreach(var item in calculated)
                {
                    lineNo++;
                    using(var cmd=new SQLiteCommand(@"INSERT INTO PurchaseInvoiceLines
(PurchaseInvoiceId,LineNo,WeighbridgeOperationId,ProductId,AllocatedSourceKg,BasketCount,BasketUnitKg,DeductBasketWeight,LossPercent,WastePercent,PayableKg,UnitPriceRial,LineAmountRial,Notes)
VALUES(@invoice,@line,@operation,@product,@source,@baskets,@basketKg,@deduct,@loss,@waste,@payable,@price,@amount,'')",c,tx))
                    {
                        cmd.Parameters.AddWithValue("@invoice",purchaseInvoiceId); cmd.Parameters.AddWithValue("@line",lineNo);
                        cmd.Parameters.AddWithValue("@operation",item.Item1.OperationId);
                        cmd.Parameters.AddWithValue("@product",GetProductId(c,tx,item.Item1.OperationId));
                        cmd.Parameters.AddWithValue("@source",item.Item1.AllocatedKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@baskets",GetBasketCount(c,tx,item.Item1.OperationId));
                        cmd.Parameters.AddWithValue("@basketKg",item.Item1.BasketUnitKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@deduct",item.Item1.DeductBasketWeight?1:0);
                        cmd.Parameters.AddWithValue("@loss",item.Item1.LossPercent.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@waste",item.Item1.WastePercent.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@payable",item.Item3.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@price",item.Item1.UnitPriceRial.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@amount",item.Item4); cmd.ExecuteNonQuery();
                    }
                    using(var cmd=new SQLiteCommand(@"INSERT INTO PurchaseInvoiceSources(PurchaseInvoiceId,WeighbridgeOperationId,SourceNetKg,AllocatedKg,CreatedAt)
VALUES(@invoice,@operation,@source,@allocated,@at)",c,tx))
                    {
                        cmd.Parameters.AddWithValue("@invoice",purchaseInvoiceId); cmd.Parameters.AddWithValue("@operation",item.Item1.OperationId);
                        cmd.Parameters.AddWithValue("@source",item.Item1.AllocatedKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@allocated",item.Item1.AllocatedKg.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture)); cmd.ExecuteNonQuery();
                    }
                }
                Audit(c,tx,"PURCHASE_INVOICE_CREATE",docId,"sources="+lines.Count);
                tx.Commit();
                return new InvoiceCreationResult { DocumentId=docId,DocumentNo=docNo,AmountRial=final,SystemAmountRial=subtotal,VarianceRial=final-subtotal };
            }
        }

        public static InvoiceCreationResult CreateSale(int partyId, long operationId, DateTime date, string saleMode,
            decimal unitPriceRialPerKg, long declaredGrossRial, decimal commissionPercent, long declaredNetRial,
            IList<SaleChargeInput> charges, string notes)
        {
            return CreateSale(partyId, operationId, date, saleMode, unitPriceRialPerKg, declaredGrossRial,
                commissionPercent, declaredNetRial, charges, notes, 0L, "NOT_APPLICABLE");
        }

        public static InvoiceCreationResult CreateSale(int partyId, long operationId, DateTime date, string saleMode,
            decimal unitPriceRialPerKg, long declaredGrossRial, decimal commissionPercent, long declaredNetRial,
            IList<SaleChargeInput> charges, string notes, long vatRial, string vatTreatment)
        {
            if (partyId<=0 || operationId<=0) throw new ArgumentException("طرف حساب و قبض خروج الزامی است.");
            if (saleMode!="CONSIGNMENT" && saleMode!="OUTRIGHT") throw new ArgumentException("نوع فروش نامعتبر است.");
            if (unitPriceRialPerKg<=0m || declaredGrossRial<0 || declaredNetRial<0 || commissionPercent<0m || commissionPercent>100m || vatRial<0)
                throw new ArgumentException("مقادیر فروش نامعتبر است.");
            if (vatTreatment!="NOT_APPLICABLE" && vatTreatment!="ADDED" && vatTreatment!="INCLUDED")
                throw new ArgumentException("نحوه اعمال مالیات بر ارزش افزوده نامعتبر است.");
            if (vatRial>0 && vatTreatment=="NOT_APPLICABLE")
                throw new ArgumentException("برای مبلغ مالیات، حالت افزوده یا مشمول در مبلغ را انتخاب کنید.");
            long documentAmountRial = vatTreatment=="ADDED" ? checked(declaredNetRial+vatRial) : declaredNetRial;
            charges=charges ?? new List<SaleChargeInput>();
            if (charges.Any(x=>x.AmountRial<0 || (x.ChargeType!="COMMISSION" && x.ChargeType!="TRANSPORT" && x.ChargeType!="MISC") ||
                (x.Treatment!="COMPANY_PAID" && x.Treatment!="DEDUCT_FROM_PROCEEDS") ||
                (x.Treatment=="COMPANY_PAID" && string.IsNullOrWhiteSpace(x.CostCenterCode))))
                throw new ArgumentException("هزینه‌های فروش نامعتبر است.");
            using(var c=Database.Open())
            using(var tx=c.BeginTransaction())
            {
                int sourceParty,productId,baskets; decimal netKg; string direction,status; string docNo;
                using(var cmd=new SQLiteCommand(@"SELECT PartyId,ProductId,BasketCount,CAST(NetWeightKg AS TEXT),Direction,Status
FROM WeighbridgeOperations WHERE Id=@id",c,tx))
                {
                    cmd.Parameters.AddWithValue("@id",operationId);
                    using(var r=cmd.ExecuteReader())
                    {
                        if(!r.Read()) throw new InvalidOperationException("قبض خروج پیدا نشد.");
                        sourceParty=r.GetInt32(0); productId=r.GetInt32(1); baskets=r.GetInt32(2);
                        netKg=decimal.Parse(r.GetString(3),CultureInfo.InvariantCulture); direction=r.GetString(4); status=r.GetString(5);
                    }
                }
                if(netKg<=0m) throw new InvalidOperationException("وزن خالص قبض خروج باید بیشتر از صفر باشد.");
                if(sourceParty!=partyId || direction!="OUT" || status!="APPROVED")
                    throw new InvalidOperationException("فقط قبض خروج تأییدشده همین طرف حساب قابل فاکتور فروش است.");
                using(var cmd=new SQLiteCommand("SELECT COUNT(*) FROM SaleInvoices WHERE WeighbridgeExitOperationId=@id",c,tx))
                {cmd.Parameters.AddWithValue("@id",operationId); if(Convert.ToInt32(cmd.ExecuteScalar(),CultureInfo.InvariantCulture)>0) throw new InvalidOperationException("این قبض خروج قبلاً فاکتور شده است.");}
                int year=new PersianCalendar().GetYear(date);
                docNo=NextDocumentNo(c,tx,"SALE_INVOICE",year);
                long systemGross=checked((long)decimal.Round(netKg*unitPriceRialPerKg,0,MidpointRounding.AwayFromZero));
                decimal commissionExact=systemGross*commissionPercent/100m;
                long commission=checked((long)decimal.Round(commissionExact,0,MidpointRounding.AwayFromZero));
                long deducted=charges.Where(x=>x.Treatment=="DEDUCT_FROM_PROCEEDS" && x.ChargeType!="COMMISSION").Sum(x=>x.AmountRial);
                long systemNet=checked(systemGross-commission-deducted);
                if(systemNet<0) throw new InvalidOperationException("هزینه‌ها و کمیسیون از مبلغ فروش بیشتر هستند.");
                long variance=checked(declaredNetRial-systemNet);
                string saleDocumentType=saleMode=="CONSIGNMENT"?"SALE_INVOICE_CONSIGNMENT":"SALE_INVOICE_OUTRIGHT";
                int docId=InsertDocument(c,tx,docNo,saleDocumentType,date,partyId,documentAmountRial,notes);
                using(var cmd=new SQLiteCommand(@"INSERT INTO SaleInvoices
(DocumentId,WeighbridgeExitOperationId,PartyId,SaleMode,DeclaredAmountRial,SystemCalculatedGrossRial,CommissionPercent,CommissionRial,DeclaredNetRial,SystemCalculatedNetRial,NetVarianceRial,CalculationSnapshotJson,VatRial,VatTreatment)
VALUES(@d,@op,@p,@mode,@declared,@gross,@percent,@commission,@net,@system,@variance,@snapshot,@vat,@vatTreatment)",c,tx))
                {
                    cmd.Parameters.AddWithValue("@d",docId);cmd.Parameters.AddWithValue("@op",operationId);cmd.Parameters.AddWithValue("@p",partyId);
                    cmd.Parameters.AddWithValue("@mode",saleMode);cmd.Parameters.AddWithValue("@declared",declaredGrossRial);
                    cmd.Parameters.AddWithValue("@gross",systemGross);cmd.Parameters.AddWithValue("@percent",commissionPercent.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@commission",commission);cmd.Parameters.AddWithValue("@net",declaredNetRial);
                    cmd.Parameters.AddWithValue("@system",systemNet);cmd.Parameters.AddWithValue("@variance",variance);
                    cmd.Parameters.AddWithValue("@snapshot","{\"commission\":"+commissionPercent.ToString(CultureInfo.InvariantCulture)+",\"declaredNet\":"+declaredNetRial+",\"vatRial\":"+vatRial+",\"vatTreatment\":\""+vatTreatment+"\"}");
                    cmd.Parameters.AddWithValue("@vat",vatRial);cmd.Parameters.AddWithValue("@vatTreatment",vatTreatment);
                    cmd.ExecuteNonQuery();
                }
                int saleInvoiceId=Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
                using(var cmd=new SQLiteCommand(@"INSERT INTO SaleInvoiceLines
(SaleInvoiceId,LineNo,ProductId,BasketCount,GrossKg,LossPercent,SaleableKg,UnitPriceRial,SystemCalculatedAmountRial,Notes)
VALUES(@i,1,@product,@baskets,@kg,'0',@kg,@unitPrice,@gross,'')",c,tx))
                {
                    cmd.Parameters.AddWithValue("@i",saleInvoiceId);cmd.Parameters.AddWithValue("@product",productId);
                    cmd.Parameters.AddWithValue("@baskets",baskets);cmd.Parameters.AddWithValue("@kg",netKg.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@unitPrice",unitPriceRialPerKg.ToString(CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@gross",systemGross);cmd.ExecuteNonQuery();
                }
                foreach(var charge in charges)
                {
                    using(var cmd=new SQLiteCommand(@"INSERT INTO SaleInvoiceCharges
(SaleInvoiceId,ChargeType,Treatment,ExpenseCategoryId,PayeePartyId,AmountRial,Description,CostCenterCode)
VALUES(@i,@type,@treatment,@category,@payee,@amount,@description,@cost)",c,tx))
                    {
                        cmd.Parameters.AddWithValue("@i",saleInvoiceId);cmd.Parameters.AddWithValue("@type",charge.ChargeType);
                        cmd.Parameters.AddWithValue("@treatment",charge.Treatment);
                        cmd.Parameters.AddWithValue("@category",charge.ExpenseCategoryId>0?(object)charge.ExpenseCategoryId:DBNull.Value);
                        cmd.Parameters.AddWithValue("@payee",charge.PayeePartyId.HasValue?(object)charge.PayeePartyId.Value:DBNull.Value);
                        cmd.Parameters.AddWithValue("@amount",charge.AmountRial);cmd.Parameters.AddWithValue("@description",charge.Description??"");
                        cmd.Parameters.AddWithValue("@cost",string.IsNullOrWhiteSpace(charge.CostCenterCode)?(object)DBNull.Value:charge.CostCenterCode.Trim());cmd.ExecuteNonQuery();
                    }
                    if(charge.Treatment=="COMPANY_PAID")
                        CreateCompanyExpense(c,tx,saleInvoiceId,partyId,date,charge,notes);
                }
                Audit(c,tx,"SALE_INVOICE_CREATE",docId,"operation="+operationId+";variance="+variance);
                tx.Commit();
                return new InvoiceCreationResult {DocumentId=docId,DocumentNo=docNo,AmountRial=documentAmountRial,SystemAmountRial=systemNet,VarianceRial=variance};
            }
        }

        private static void CreateCompanyExpense(SQLiteConnection c,SQLiteTransaction tx,int saleInvoiceId,int partyId,DateTime date,SaleChargeInput charge,string notes)
        {
            if(charge.ExpenseCategoryId<=0) throw new InvalidOperationException("برای هزینه شرکت، دسته هزینه الزامی است.");
            if(!charge.PayeePartyId.HasValue) throw new InvalidOperationException("برای هزینه شرکت، طرف دریافت‌کننده وجه را انتخاب کنید.");
            if(string.IsNullOrWhiteSpace(charge.CostCenterCode)) throw new InvalidOperationException("برای هزینه شرکت، مرکز هزینه الزامی است.");
            CostCenterService.ValidateActiveCode(charge.CostCenterCode);
            string no=NextDocumentNo(c,tx,"EXPENSE",new PersianCalendar().GetYear(date));
            int expenseDoc=InsertDocument(c,tx,no,"EXPENSE_UNPAID",date,charge.PayeePartyId.Value,charge.AmountRial,charge.Description);
            using(var cmd=new SQLiteCommand(@"INSERT INTO ExpenseDocuments
(DocumentId,ExpenseCategoryId,PayeePartyId,AmountRial,PaymentMethod,CostCenterCode,SourceSaleInvoiceId,Treatment,Description)
VALUES(@d,@cat,@payee,@amount,'UNPAID',@cost,@sale,'COMPANY_EXPENSE',@desc)",c,tx))
            {
                cmd.Parameters.AddWithValue("@d",expenseDoc);cmd.Parameters.AddWithValue("@cat",charge.ExpenseCategoryId);
                cmd.Parameters.AddWithValue("@payee",charge.PayeePartyId.HasValue?(object)charge.PayeePartyId.Value:DBNull.Value);
                cmd.Parameters.AddWithValue("@amount",charge.AmountRial);cmd.Parameters.AddWithValue("@cost",charge.CostCenterCode.Trim());cmd.Parameters.AddWithValue("@sale",saleInvoiceId);
                cmd.Parameters.AddWithValue("@desc",charge.Description??"");cmd.ExecuteNonQuery();
            }
            using(var cmd=new SQLiteCommand(@"INSERT INTO ExpenseLines(ExpenseDocumentId,LineNo,ExpenseCategoryId,Description,AmountRial,CostCenterCode)
VALUES(@d,1,@cat,@desc,@amount,@cost)",c,tx))
            {
                cmd.Parameters.AddWithValue("@d",expenseDoc);cmd.Parameters.AddWithValue("@cat",charge.ExpenseCategoryId);
                cmd.Parameters.AddWithValue("@desc",charge.Description??charge.ChargeType);cmd.Parameters.AddWithValue("@amount",charge.AmountRial);cmd.Parameters.AddWithValue("@cost",charge.CostCenterCode.Trim());cmd.ExecuteNonQuery();
            }
        }

        private static int InsertDocument(SQLiteConnection c,SQLiteTransaction tx,string no,string type,DateTime date,int party,long amount,string notes)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO Documents(DocumentNo,DocumentType,DocumentDate,Status,PartyId,AmountRial,Notes,CreatedBy,CreatedAt,IdempotencyKey)
VALUES(@no,@type,@date,'REVIEW',@party,@amount,@notes,@user,@at,@key)",c,tx))
            {
                cmd.Parameters.AddWithValue("@no",no);cmd.Parameters.AddWithValue("@type",type);
                cmd.Parameters.AddWithValue("@date",date.ToString("o",CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@party",party);cmd.Parameters.AddWithValue("@amount",amount);
                cmd.Parameters.AddWithValue("@notes",notes??"");cmd.Parameters.AddWithValue("@user",Session.UserId);
                cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@key",Guid.NewGuid().ToString("N"));
                cmd.ExecuteNonQuery();
            }
            return Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()",c,tx).ExecuteScalar(),CultureInfo.InvariantCulture);
        }

        private static string NextDocumentNo(SQLiteConnection c,SQLiteTransaction tx,string type,int year)
        {
            string key="DOC:"+type+":"+year.ToString(CultureInfo.InvariantCulture);
            using(var cmd=new SQLiteCommand("INSERT OR IGNORE INTO NumberSequences(SequenceKey,LastValue) VALUES(@k,0)",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            using(var cmd=new SQLiteCommand("UPDATE NumberSequences SET LastValue=LastValue+1 WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);cmd.ExecuteNonQuery();}
            long n; using(var cmd=new SQLiteCommand("SELECT LastValue FROM NumberSequences WHERE SequenceKey=@k",c,tx)){cmd.Parameters.AddWithValue("@k",key);n=Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);}
            return type+"-"+year.ToString(CultureInfo.InvariantCulture)+"-"+n.ToString("D6",CultureInfo.InvariantCulture);
        }

        private static int GetProductId(SQLiteConnection c,SQLiteTransaction tx,long op)
        { using(var cmd=new SQLiteCommand("SELECT ProductId FROM WeighbridgeOperations WHERE Id=@id",c,tx)){cmd.Parameters.AddWithValue("@id",op);return Convert.ToInt32(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);} }
        private static int GetBasketCount(SQLiteConnection c,SQLiteTransaction tx,long op)
        { using(var cmd=new SQLiteCommand("SELECT BasketCount FROM WeighbridgeOperations WHERE Id=@id",c,tx)){cmd.Parameters.AddWithValue("@id",op);return Convert.ToInt32(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);} }
        private static decimal GetNetKg(SQLiteConnection c,SQLiteTransaction tx,long op)
        { using(var cmd=new SQLiteCommand("SELECT CAST(NetWeightKg AS TEXT) FROM WeighbridgeOperations WHERE Id=@id",c,tx)){cmd.Parameters.AddWithValue("@id",op);return decimal.Parse(Convert.ToString(cmd.ExecuteScalar(),CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);} }

        private static string BuildPurchaseSnapshot(IEnumerable<Tuple<PurchaseInvoiceLineInput,decimal,decimal,long>> rows)
        {
            return "{\"lines\":["+string.Join(",",rows.Select(x=>"{\"operation\":"+x.Item1.OperationId+",\"allocatedKg\":"+x.Item1.AllocatedKg.ToString(CultureInfo.InvariantCulture)+",\"payableKg\":"+x.Item3.ToString(CultureInfo.InvariantCulture)+",\"amountRial\":"+x.Item4+"}"))+"]}";
        }

        private static void Audit(SQLiteConnection c,SQLiteTransaction tx,string action,int id,string detail)
        {
            using(var cmd=new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'Invoice',@id,@at,@detail)",c,tx))
            {
                cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@a",action);
                cmd.Parameters.AddWithValue("@id",id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@detail",detail??"");cmd.ExecuteNonQuery();
            }
        }
    }
}