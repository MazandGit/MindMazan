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

    public partial class InvoiceWorkbenchWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler DataChanged;
        private readonly ObservableCollection<PurchaseInvoiceEditorRow> _purchaseRows=new ObservableCollection<PurchaseInvoiceEditorRow>();
        private bool _startOnSale;
        public bool StartOnSale { get { return _startOnSale; } set { _startOnSale=value; if(value && InvoiceTabs!=null) InvoiceTabs.SelectedIndex=1; } }
        public InvoiceWorkbenchWindow()
        {
            InitializeComponent();
            PurchaseDateBox.SelectedDate=DateTime.Today;SaleDateBox.SelectedDate=DateTime.Today;
            if(StartOnSale) InvoiceTabs.SelectedIndex=1;
            SaleModeBox.SelectedIndex=0;TransportTreatmentBox.SelectedIndex=0;MiscTreatmentBox.SelectedIndex=0;
            PurchaseSourcesGrid.ItemsSource=_purchaseRows;
            var parties=Database.GetParties();
            PurchasePartyBox.ItemsSource=parties;SalePartyBox.ItemsSource=parties;SaleExpensePayeeBox.ItemsSource=parties;
            ExpenseCategoryBox.ItemsSource=GetExpenseCategories();
            if(parties.Count>0){PurchasePartyBox.SelectedIndex=0;SalePartyBox.SelectedIndex=0;SaleExpensePayeeBox.SelectedIndex=0;}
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
                if(transport>0)charges.Add(new SaleChargeInput{ChargeType="TRANSPORT",Treatment=((ComboBoxItem)TransportTreatmentBox.SelectedItem).Tag.ToString(),ExpenseCategoryId=category,PayeePartyId=SaleExpensePayeeBox.SelectedValue==null?(int?)null:Convert.ToInt32(SaleExpensePayeeBox.SelectedValue,CultureInfo.InvariantCulture),AmountRial=transport,Description="کرایه حمل محموله"});
                if(misc>0)charges.Add(new SaleChargeInput{ChargeType="MISC",Treatment=((ComboBoxItem)MiscTreatmentBox.SelectedItem).Tag.ToString(),ExpenseCategoryId=category,PayeePartyId=SaleExpensePayeeBox.SelectedValue==null?(int?)null:Convert.ToInt32(SaleExpensePayeeBox.SelectedValue,CultureInfo.InvariantCulture),AmountRial=misc,Description="هزینه متفرقه محموله"});
                var result=InvoiceService.CreateSale(Convert.ToInt32(SalePartyBox.SelectedValue,CultureInfo.InvariantCulture),source.OperationId,
                    SaleDateBox.SelectedDate??DateTime.Today,mode,ParseDecimal(SaleUnitPriceBox.Text,0m),ParseLong(DeclaredGrossBox.Text),
                    ParseDecimal(CommissionPercentBox.Text,0m),ParseLong(DeclaredNetBox.Text),charges,SaleNotesBox.Text);
                StatusText.Text="فاکتور "+result.DocumentNo+" در وضعیت REVIEW ثبت شد. صافی اعلامی: "+result.AmountRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                    " ریال؛ صافی سیستمی: "+result.SystemAmountRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+
                    "؛ مغایرت اعلامی−سیستمی: "+result.VarianceRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال.";
                SaleParty_Changed(null,null);
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void SaleSource_Changed(object sender,SelectionChangedEventArgs e){UpdateSalePreview();}
        private void UpdateSalePreview()
        {
            var s=SaleSourceBox.SelectedItem as InvoiceSourceRow;
            SalePreviewText.Text=s==null?"قبض خروجی انتخاب نشده است.":"وزن خالص باسکول: "+s.NetKg.ToString("N2",CultureInfo.GetCultureInfo("fa-IR"))+" kg | شماره قبض: "+s.DocumentNo;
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