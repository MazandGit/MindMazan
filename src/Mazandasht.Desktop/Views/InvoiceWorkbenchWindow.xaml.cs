using System;
using System.Collections.ObjectModel;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public sealed class PurchaseInvoiceEditorRow : InvoiceSourceRow
    {
        public bool Selected { get; set; }
        public decimal AllocatedKg { get; set; }
        public decimal BasketUnitKg { get; set; }
        public bool DeductBasketWeight { get; set; }
        public decimal LossPercent { get; set; }
        public decimal WastePercent { get; set; }
        public long UnitPriceRial { get; set; }
    }

    public sealed class ExpenseCategoryOption
    {
        public int Id { get; set; }
        public string Title { get; set; }
    }

    public sealed class PaymentBankAccountOption
    {
        public int Id { get; set; }
        public string Title { get; set; }
    }

    public partial class InvoiceWorkbenchWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler DataChanged;
        private readonly ObservableCollection<PurchaseInvoiceEditorRow> _purchaseRows=new ObservableCollection<PurchaseInvoiceEditorRow>();
        private readonly ObservableCollection<PaymentInvoiceAllocationRow> _paymentInvoices=new ObservableCollection<PaymentInvoiceAllocationRow>();
        private readonly ObservableCollection<PaymentCreditRow> _paymentCredits=new ObservableCollection<PaymentCreditRow>();
        private readonly ObservableCollection<PaymentCreditRow> _paymentHistory=new ObservableCollection<PaymentCreditRow>();
        private bool _startOnSale;
        public bool StartOnSale { get { return _startOnSale; } set { _startOnSale=value; if(InvoiceTabs!=null) InvoiceTabs.SelectedIndex=value?1:0; } }
        public InvoiceWorkbenchWindow()
        {
            InitializeComponent();
            var parties=Database.GetParties();
            PurchaseDateBox.SelectedDate=DateTime.Today;
            SaleDateBox.SelectedDate=DateTime.Today;
            PaymentAtBox.SelectedDate=DateTime.Today;
            PaymentDueDateBox.SelectedDate=DateTime.Today.AddDays(30);
            PaymentPartyBox.ItemsSource=parties;
            PaymentDirectionBox.SelectedIndex=0;
            PaymentMethodBox.SelectedIndex=0;
            PaymentBankAccountBox.ItemsSource=GetPaymentBankAccounts();
            if(PaymentBankAccountBox.Items.Count>0)PaymentBankAccountBox.SelectedIndex=0;
            PaymentInvoicesGrid.ItemsSource=_paymentInvoices;
            PaymentCreditsGrid.ItemsSource=_paymentCredits;
            PaymentHistoryGrid.ItemsSource=_paymentHistory;
            PaymentHistoryGrid.ItemsSource=_paymentHistory;
            UpdatePaymentMethodFields();
            SaleModeBox.SelectedIndex=0;
            SaleVatTreatmentBox.SelectedIndex=0;
            TransportTreatmentBox.SelectedIndex=0;
            MiscTreatmentBox.SelectedIndex=0;
            SaleExpenseCostCenterBox.ItemsSource=CostCenterService.GetActiveCostCenters();
            if(SaleExpenseCostCenterBox.Items.Count>0)SaleExpenseCostCenterBox.SelectedIndex=0;
            PurchaseSourcesGrid.ItemsSource=_purchaseRows;
            PurchasePartyBox.ItemsSource=parties;
            SalePartyBox.ItemsSource=parties;
            SaleExpensePayeeBox.ItemsSource=parties;
            ExpenseCategoryBox.ItemsSource=GetExpenseCategories();
            if(parties.Count>0)
            {
                PaymentPartyBox.SelectedIndex=0;
                PurchasePartyBox.SelectedIndex=0;
                SalePartyBox.SelectedIndex=0;
                SaleExpensePayeeBox.SelectedIndex=0;
            }
            if(StartOnSale)InvoiceTabs.SelectedIndex=1;
        }
        private static ObservableCollection<ExpenseCategoryOption> GetExpenseCategories()
        {
            var rows=new ObservableCollection<ExpenseCategoryOption>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand("SELECT Id,Title FROM ExpenseCategories WHERE IsActive=1 ORDER BY Title",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new ExpenseCategoryOption{Id=r.GetInt32(0),Title=r.GetString(1)});
            return rows;
        }
        private void PurchaseParty_Changed(object sender,SelectionChangedEventArgs e)
        {
            if(PurchaseSourcesGrid==null||PurchasePartyBox.SelectedValue==null)return;
            try{
                _purchaseRows.Clear();
                decimal basket=ParseDecimal(BasketUnitBox.Text,1.5m),loss=ParseDecimal(LossDefaultBox.Text,1m),waste=ParseDecimal(WasteDefaultBox.Text,0m);
                foreach(var s in InvoiceService.GetUninvoicedInbound(Convert.ToInt32(PurchasePartyBox.SelectedValue,CultureInfo.InvariantCulture)))
                    _purchaseRows.Add(new PurchaseInvoiceEditorRow{OperationId=s.OperationId,DocumentNo=s.DocumentNo,PartyId=s.PartyId,PartyName=s.PartyName,
                        ProductId=s.ProductId,ProductName=s.ProductName,NetKg=s.NetKg,BasketCount=s.BasketCount,OperationDate=s.OperationDate,
                        Selected=false,AllocatedKg=s.NetKg,BasketUnitKg=basket,DeductBasketWeight=true,LossPercent=loss,WastePercent=waste,UnitPriceRial=0});
                StatusText.Text=_purchaseRows.Count+" قبض ورودی تأییدشده و فاکتورنشده پیدا شد.";
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void SaleParty_Changed(object sender,SelectionChangedEventArgs e)
        {
            if(SaleSourceBox==null||SalePartyBox.SelectedValue==null)return;
            try{SaleSourceBox.ItemsSource=InvoiceService.GetUninvoicedOutbound(Convert.ToInt32(SalePartyBox.SelectedValue,CultureInfo.InvariantCulture));if(SaleSourceBox.Items.Count>0)SaleSourceBox.SelectedIndex=0;UpdateSalePreview();}
            catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void CreatePurchase_Click(object sender,RoutedEventArgs e)
        {
            try{
                PurchaseSourcesGrid.CommitEdit(DataGridEditingUnit.Cell,true);PurchaseSourcesGrid.CommitEdit(DataGridEditingUnit.Row,true);
                var selected=_purchaseRows.Where(x=>x.Selected).ToList();
                if(selected.Count==0)throw new InvalidOperationException("حداقل یک قبض را انتخاب کنید.");
                var lines=selected.Select(x=>new PurchaseInvoiceLineInput{OperationId=x.OperationId,AllocatedKg=x.AllocatedKg,
                    BasketUnitKg=x.BasketUnitKg,DeductBasketWeight=x.DeductBasketWeight,LossPercent=x.LossPercent,WastePercent=x.WastePercent,UnitPriceRial=x.UnitPriceRial}).ToList();
                var result=InvoiceService.CreatePurchase(Convert.ToInt32(PurchasePartyBox.SelectedValue,CultureInfo.InvariantCulture),
                    PurchaseDateBox.SelectedDate??DateTime.Today,lines,ParseLong(DiscountBox.Text),ParseLong(VatBox.Text),ParseLong(OtherAdjustBox.Text),
                    PhysicalInvoiceBox.Text,"ثبت از میزکار فاکتور خرید");
                StatusText.Text="فاکتور "+result.DocumentNo+" با مبلغ "+result.AmountRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال در وضعیت REVIEW ثبت شد.";
                PurchaseParty_Changed(null,null);
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void CreateSale_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(SalePartyBox.SelectedValue==null||SaleSourceBox.SelectedItem==null)throw new InvalidOperationException("طرف حساب و قبض خروج را انتخاب کنید.");
                var source=(InvoiceSourceRow)SaleSourceBox.SelectedItem;
                string mode=((ComboBoxItem)SaleModeBox.SelectedItem).Tag.ToString();
                var charges=new System.Collections.Generic.List<SaleChargeInput>();
                long transport=ParseLong(TransportBox.Text),misc=ParseLong(MiscBox.Text);
                int category=ExpenseCategoryBox.SelectedValue==null?0:Convert.ToInt32(ExpenseCategoryBox.SelectedValue,CultureInfo.InvariantCulture);
                string costCenter=Convert.ToString(SaleExpenseCostCenterBox.SelectedValue,CultureInfo.InvariantCulture);
                if(transport>0)charges.Add(new SaleChargeInput{ChargeType="TRANSPORT",Treatment=((ComboBoxItem)TransportTreatmentBox.SelectedItem).Tag.ToString(),ExpenseCategoryId=category,PayeePartyId=SaleExpensePayeeBox.SelectedValue==null?(int?)null:Convert.ToInt32(SaleExpensePayeeBox.SelectedValue,CultureInfo.InvariantCulture),AmountRial=transport,Description="کرایه حمل محموله",CostCenterCode=costCenter});
                if(misc>0)charges.Add(new SaleChargeInput{ChargeType="MISC",Treatment=((ComboBoxItem)MiscTreatmentBox.SelectedItem).Tag.ToString(),ExpenseCategoryId=category,PayeePartyId=SaleExpensePayeeBox.SelectedValue==null?(int?)null:Convert.ToInt32(SaleExpensePayeeBox.SelectedValue,CultureInfo.InvariantCulture),AmountRial=misc,Description="هزینه متفرقه محموله",CostCenterCode=costCenter});
                long vat=ParseLong(SaleVatBox.Text);
                string vatTreatment=((ComboBoxItem)SaleVatTreatmentBox.SelectedItem).Tag.ToString();
                var result=InvoiceService.CreateSale(Convert.ToInt32(SalePartyBox.SelectedValue,CultureInfo.InvariantCulture),source.OperationId,
                    SaleDateBox.SelectedDate??DateTime.Today,mode,ParseDecimal(SaleUnitPriceBox.Text,0m),ParseLong(DeclaredGrossBox.Text),
                    ParseDecimal(CommissionPercentBox.Text,0m),ParseLong(DeclaredNetBox.Text),charges,SaleNotesBox.Text,vat,vatTreatment);
                StatusText.Text="فاکتور "+result.DocumentNo+" در وضعیت REVIEW ثبت شد. مبلغ نهایی سند با اعمال مالیات: "+result.AmountRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                    " ریال؛ صافی سیستمی: "+result.SystemAmountRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                    "؛ مغایرت اعلامی−سیستمی: "+result.VarianceRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال.";
                SaleParty_Changed(null,null);
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private static ObservableCollection<PaymentBankAccountOption> GetPaymentBankAccounts()
        {
            var rows=new ObservableCollection<PaymentBankAccountOption>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand("SELECT Id,AccountTitle FROM BankAccounts WHERE IsActive=1 ORDER BY AccountCode",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new PaymentBankAccountOption{Id=r.GetInt32(0),Title=r.GetString(1)});
            return rows;
        }

        private string SelectedPaymentDirection()
        {
            return PaymentDirectionBox.SelectedItem==null?"PAYMENT":((ComboBoxItem)PaymentDirectionBox.SelectedItem).Tag.ToString();
        }

        private string SelectedPaymentMethod()
        {
            return PaymentMethodBox.SelectedItem==null?"CASH":((ComboBoxItem)PaymentMethodBox.SelectedItem).Tag.ToString();
        }

        private void UpdatePaymentMethodFields()
        {
            string method=SelectedPaymentMethod();
            bool bank=method=="BANK_TRANSFER"||method=="CHEQUE";
            PaymentBankPanel.Visibility=bank?Visibility.Visible:Visibility.Collapsed;
            PaymentChequePanel.Visibility=method=="CHEQUE"?Visibility.Visible:Visibility.Collapsed;
            PaymentDuePanel.Visibility=method=="CHEQUE"?Visibility.Visible:Visibility.Collapsed;
        }

        private void PaymentMethod_Changed(object sender,SelectionChangedEventArgs e)
        {
            if(PaymentBankPanel==null)return;
            UpdatePaymentMethodFields();
        }

        private void PaymentParty_Changed(object sender,SelectionChangedEventArgs e)
        {
            if(PaymentInvoicesGrid==null)return;
            RefreshPaymentAccount();
        }

        private void PaymentDirection_Changed(object sender,SelectionChangedEventArgs e)
        {
            if(PaymentInvoicesGrid==null)return;
            RefreshPaymentAccount();
        }

        private void RefreshPaymentAccount_Click(object sender,RoutedEventArgs e)
        {
            try{RefreshPaymentAccount();}catch(Exception ex){PaymentStatusText.Text=ex.Message;}
        }

        private void RefreshPaymentAccount()
        {
            if(PaymentPartyBox==null||PaymentPartyBox.SelectedValue==null)return;
            int partyId=Convert.ToInt32(PaymentPartyBox.SelectedValue,CultureInfo.InvariantCulture);
            string direction=SelectedPaymentDirection();
            _paymentInvoices.Clear();
            foreach(var row in PaymentAllocationService.GetPartyInvoices(partyId,direction))_paymentInvoices.Add(row);
            _paymentCredits.Clear();
            foreach(var row in PaymentAllocationService.GetAvailableCredits(partyId,direction))_paymentCredits.Add(row);
            _paymentHistory.Clear();
            foreach(var row in PaymentAllocationService.GetPaymentHistory(partyId,direction))_paymentHistory.Add(row);
            var summary=PaymentAllocationService.GetPartySummary(partyId);
            var culture=CultureInfo.GetCultureInfo("fa-IR");
            PaymentPayableText.Text=summary.PayableRial.ToString("N0",culture)+" ریال";
            PaymentReceivableText.Text=summary.ReceivableRial.ToString("N0",culture)+" ریال";
            PaymentCreditText.Text=summary.UnallocatedPaymentCreditRial.ToString("N0",culture)+" ریال";
            ReceiptCreditText.Text=summary.UnallocatedReceiptCreditRial.ToString("N0",culture)+" ریال";
            PaymentStatusText.Text="فاکتورهای تأییدشده و اعتبارهای آزاد بارگذاری شدند. اسناد REVIEW تا تأیید مدیر در مانده قطعی اثر ندارند.";
        }

        private void CreatePayment_Click(object sender,RoutedEventArgs e)
        {
            try
            {
                if(PaymentPartyBox.SelectedValue==null)throw new InvalidOperationException("طرف حساب پرداخت/دریافت را انتخاب کنید.");
                var selected=_paymentInvoices.Where(x=>x.Selected).ToList();
                if(selected.Any(x=>x.AllocationAmountRial<=0))throw new InvalidOperationException("برای هر فاکتور انتخاب‌شده مبلغ تخصیص مثبت وارد کنید.");
                var allocations=selected.Select(x=>new PaymentAllocationLineInput{TargetDocumentId=x.DocumentId,AmountRial=x.AllocationAmountRial}).ToList();
                int? bank=PaymentBankAccountBox.SelectedValue==null?(int?)null:Convert.ToInt32(PaymentBankAccountBox.SelectedValue,CultureInfo.InvariantCulture);
                var result=PaymentAllocationService.CreatePaymentAndAllocate(new PaymentCreateInput{
                    PartyId=Convert.ToInt32(PaymentPartyBox.SelectedValue,CultureInfo.InvariantCulture),
                    Direction=SelectedPaymentDirection(),Method=SelectedPaymentMethod(),AmountRial=ParseLong(PaymentAmountBox.Text),
                    PaymentAt=PaymentAtBox.SelectedDate??DateTime.Today,BankAccountId=bank,ChequeNo=PaymentChequeNoBox.Text,
                    DueDate=PaymentDueDateBox.SelectedDate,ReferenceNo=PaymentReferenceBox.Text,Description=PaymentDescriptionBox.Text,
                    Allocations=allocations
                });
                PaymentStatusText.Text="سند "+result.DocumentNo+" با وضعیت REVIEW ثبت شد. تخصیص: "+result.AllocatedRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                    " ریال؛ اعتبار آزاد پس از تأیید: "+result.UnallocatedCreditRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال.";
                RefreshPaymentAccount();
                if(DataChanged!=null)DataChanged(this,EventArgs.Empty);
            }
            catch(Exception ex){PaymentStatusText.Text=ex.Message;}
        }

        private void AllocateCredit_Click(object sender,RoutedEventArgs e)
        {
            try
            {
                var credit=PaymentCreditsGrid.SelectedItem as PaymentCreditRow;
                if(credit==null)throw new InvalidOperationException("ابتدا یک اعتبار آزاد تأییدشده را انتخاب کنید.");
                var selected=_paymentInvoices.Where(x=>x.Selected).ToList();
                if(selected.Count==0||selected.Any(x=>x.AllocationAmountRial<=0))
                    throw new InvalidOperationException("فاکتورهای مقصد و مبلغ مثبت هر تخصیص را انتخاب کنید.");
                var allocations=selected.Select(x=>new PaymentAllocationLineInput{TargetDocumentId=x.DocumentId,AmountRial=x.AllocationAmountRial}).ToList();
                PaymentAllocationService.AllocateExistingCredit(credit.PaymentTransactionId,allocations);
                PaymentStatusText.Text="اعتبار پرداخت قبلی به فاکتورهای انتخاب‌شده تخصیص یافت.";
                RefreshPaymentAccount();
                if(DataChanged!=null)DataChanged(this,EventArgs.Empty);
            }
            catch(Exception ex){PaymentStatusText.Text=ex.Message;}
        }

        private void IssueSettlementReceipt_Click(object sender,RoutedEventArgs e)
        {
            try
            {
                var invoice=PaymentInvoicesGrid.SelectedItem as PaymentInvoiceAllocationRow;
                if(invoice==null)invoice=_paymentInvoices.FirstOrDefault(x=>x.Selected);
                if(invoice==null)throw new InvalidOperationException("ابتدا فاکتور موردنظر را انتخاب کنید.");
                int receiptId=ReceiptSnapshotService.CreateInvoiceSettlementSnapshot(invoice.DocumentId);
                new ReceiptPrintWindow(receiptId){Owner=Window.GetWindow(this)}.ShowDialog();
            }
            catch(Exception ex){PaymentStatusText.Text=ex.Message;}
        }

        private void IssuePaymentReceipt_Click(object sender,RoutedEventArgs e)
        {
            try
            {
                var payment=PaymentHistoryGrid.SelectedItem as PaymentCreditRow;
                if(payment==null)throw new InvalidOperationException("ابتدا سند پرداخت/دریافت را انتخاب کنید.");
                int receiptId=ReceiptSnapshotService.CreatePaymentReceiptSnapshot(payment.PaymentTransactionId);
                new ReceiptPrintWindow(receiptId){Owner=Window.GetWindow(this)}.ShowDialog();
            }
            catch(Exception ex){PaymentStatusText.Text=ex.Message;}
        }

        private void SaleSource_Changed(object sender,SelectionChangedEventArgs e){UpdateSalePreview();}
        private void SaleFinancialFields_Changed(object sender,RoutedEventArgs e){if(SalePreviewText!=null)UpdateSalePreview();}
        private void UpdateSalePreview()
        {
            var s=SaleSourceBox.SelectedItem as InvoiceSourceRow;
            if(s==null){SalePreviewText.Text="قبض خروجی انتخاب نشده است.";return;}
            long net=0,vat=0;
            long.TryParse(Normalize(DeclaredNetBox.Text),NumberStyles.Integer,CultureInfo.InvariantCulture,out net);
            long.TryParse(Normalize(SaleVatBox.Text),NumberStyles.Integer,CultureInfo.InvariantCulture,out vat);
            string treatment=SaleVatTreatmentBox.SelectedItem==null?"NOT_APPLICABLE":((ComboBoxItem)SaleVatTreatmentBox.SelectedItem).Tag.ToString();
            long finalAmount=treatment=="ADDED"?checked(net+vat):net;
            SalePreviewText.Text="وزن خالص باسکول: "+s.NetKg.ToString("N2",CultureInfo.GetCultureInfo("fa-IR"))+" kg | قبض: "+s.DocumentNo+
                " | صافی اعلامی: "+net.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال | مالیات: "+vat.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                " ریال | مبلغ سند: "+finalAmount.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال";
        }
        private static long ParseLong(string value)
        {long n;if(!long.TryParse(Normalize(value),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0)throw new ArgumentException("مبلغ باید عدد صحیح نامنفی ریال باشد.");return n;}
        private static decimal ParseDecimal(string value,decimal fallback)
        {decimal n;if(string.IsNullOrWhiteSpace(value))return fallback;if(!decimal.TryParse(Normalize(value),NumberStyles.Number,CultureInfo.InvariantCulture,out n)||n<0)throw new ArgumentException("عدد واردشده نامعتبر است.");return n;}
        private static string Normalize(string s)
        {if(s==null)return "";const string fa="۰۱۲۳۴۵۶۷۸۹",ar="٠١٢٣٤٥٦٧٨٩";for(int i=0;i<10;i++){s=s.Replace(fa[i],(char)('0'+i));s=s.Replace(ar[i],(char)('0'+i));}return s.Replace("٬","").Replace(",","").Trim();}
        private void Close_Click(object sender,RoutedEventArgs e){if (RequestClose != null) RequestClose(this, EventArgs.Empty);}
    }
}