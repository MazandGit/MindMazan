using System;
using System.Collections.ObjectModel;
using System.Data.SQLite;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public sealed class ChequeGridRow
    {
        public int Id { get; set; }
        public string ChequeNo { get; set; }
        public string BankCode { get; set; }
        public string Direction { get; set; }
        public string PartyName { get; set; }
        public long AmountRial { get; set; }
        public string DueDate { get; set; }
        public string Status { get; set; }
    }
    public sealed class BankAccountOption
    {
        public int Id { get; set; }
        public string Title { get; set; }
    }

    public partial class FinanceOperationsWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler DataChanged;
        public FinanceOperationsWindow()
        {
            InitializeComponent();
            ChequeDirectionBox.SelectedIndex=0;PaymentMethodBox.SelectedIndex=0;
            IssueDateBox.SelectedDate=DateTime.Today;DueDateBox.SelectedDate=DateTime.Today.AddDays(30);
            var parties=Database.GetParties();ChequePartyBox.ItemsSource=parties;ExpensePartyBox.ItemsSource=parties;
            BankBox.ItemsSource=Database.GetBanks();if(BankBox.Items.Count>0)BankBox.SelectedIndex=0;
            ExpenseCategoryBox.ItemsSource=GetCategories();if(ExpenseCategoryBox.Items.Count>0)ExpenseCategoryBox.SelectedIndex=0;
            CostCenterBox.ItemsSource=CostCenterService.GetActiveCostCenters();if(CostCenterBox.Items.Count>0)CostCenterBox.SelectedIndex=0;
            BankAccountBox.ItemsSource=GetBankAccounts();if(BankAccountBox.Items.Count>0)BankAccountBox.SelectedIndex=0;
            if(parties.Count>0){ChequePartyBox.SelectedIndex=0;ExpensePartyBox.SelectedIndex=0;}
            LoadCheques();
        }
        private static ObservableCollection<ExpenseCategoryOption> GetCategories()
        {
            var rows=new ObservableCollection<ExpenseCategoryOption>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand("SELECT Id,Title FROM ExpenseCategories WHERE IsActive=1 ORDER BY Title",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new ExpenseCategoryOption{Id=r.GetInt32(0),Title=r.GetString(1)});
            return rows;
        }
        private static ObservableCollection<BankAccountOption> GetBankAccounts()
        {
            var rows=new ObservableCollection<BankAccountOption>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand("SELECT Id,AccountTitle FROM BankAccounts WHERE IsActive=1 ORDER BY AccountCode",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new BankAccountOption{Id=r.GetInt32(0),Title=r.GetString(1)});
            return rows;
        }
        private void LoadCheques()
        {
            var rows=new ObservableCollection<ChequeGridRow>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand(@"SELECT q.Id,q.ChequeNo,q.BankCode,q.Direction,COALESCE(p.Name,''),q.AmountRial,q.DueDate,q.InstrumentStatus
FROM ChequeRegister q LEFT JOIN Parties p ON p.Id=q.PartyId ORDER BY q.DueDate,q.Id",c))
            using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new ChequeGridRow{Id=r.GetInt32(0),ChequeNo=r.GetString(1),BankCode=r.GetString(2),
                Direction=r.GetString(3),PartyName=r.GetString(4),AmountRial=r.GetInt64(5),DueDate=r.GetString(6),Status=r.GetString(7)});
            ChequesGrid.ItemsSource=rows;
        }
        private static long Money(string text)
        {long n;if(!long.TryParse(Normalize(text),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<=0)throw new ArgumentException("مبلغ باید عدد صحیح ریال و بزرگ‌تر از صفر باشد.");return n;}
        private static string Normalize(string s)
        {if(s==null)return "";const string fa="۰۱۲۳۴۵۶۷۸۹",ar="٠١٢٣٤٥٦٧٨٩";for(int i=0;i<10;i++){s=s.Replace(fa[i],(char)('0'+i));s=s.Replace(ar[i],(char)('0'+i));}return s.Replace("٬","").Replace(",","").Trim();}
        private void CreateCheque_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(BankBox.SelectedValue==null||ChequePartyBox.SelectedValue==null)throw new InvalidOperationException("بانک و طرف حساب را انتخاب کنید.");
                var result=ChequeExpenseService.CreateCheque(new ChequeCreateInput{
                    ChequeNo=ChequeNoBox.Text,BankCode=Convert.ToString(BankBox.SelectedValue),
                    Direction=((ComboBoxItem)ChequeDirectionBox.SelectedItem).Tag.ToString(),
                    PartyId=Convert.ToInt32(ChequePartyBox.SelectedValue,CultureInfo.InvariantCulture),AmountRial=Money(ChequeAmountBox.Text),
                    IssueDate=IssueDateBox.SelectedDate??DateTime.Today,DueDate=DueDateBox.SelectedDate??DateTime.MinValue,Notes=""});
                StatusText.Text="چک با شناسه "+result+" ثبت شد؛ وضعیت اولیه ISSUED.";
                LoadCheques();
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void DeliverCheque_Click(object sender,RoutedEventArgs e){RecordSelectedCheque("DELIVERED");}
        private void DepositCheque_Click(object sender,RoutedEventArgs e){RecordSelectedCheque("DEPOSITED");}
        private void ClearCheque_Click(object sender,RoutedEventArgs e){RecordSelectedCheque("CLEARED");}
        private void BounceCheque_Click(object sender,RoutedEventArgs e){RecordSelectedCheque("BOUNCED");}
        private void RecordSelectedCheque(string eventType)
        {
            var row=ChequesGrid.SelectedItem as ChequeGridRow;
            if(row==null){StatusText.Text="ابتدا چک را انتخاب کنید.";return;}
            if(MessageBox.Show("رویداد "+eventType+" برای چک "+row.ChequeNo+" ثبت شود؟","تغییر وضعیت چک",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{ChequeExpenseService.RecordChequeEvent(row.Id,eventType,"","ثبت دستی توسط مدیر");LoadCheques();StatusText.Text="رویداد چک ثبت شد.";if (DataChanged != null) DataChanged(this, EventArgs.Empty);}catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void CreateExpense_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(ExpenseCategoryBox.SelectedValue==null)throw new InvalidOperationException("سرفصل هزینه را انتخاب کنید.");
                string method=((ComboBoxItem)PaymentMethodBox.SelectedItem).Tag.ToString();
                int? bank=BankAccountBox.SelectedValue==null?(int?)null:Convert.ToInt32(BankAccountBox.SelectedValue,CultureInfo.InvariantCulture);
                int id=ChequeExpenseService.CreateExpense(Convert.ToInt32(ExpenseCategoryBox.SelectedValue,CultureInfo.InvariantCulture),
                    ExpensePartyBox.SelectedValue==null?(int?)null:Convert.ToInt32(ExpensePartyBox.SelectedValue,CultureInfo.InvariantCulture),
                    Money(ExpenseAmountBox.Text),method,bank,Convert.ToString(CostCenterBox.SelectedValue,CultureInfo.InvariantCulture),"ثبت از پنجره هزینه‌ها");
                StatusText.Text="سند هزینه "+id+" با وضعیت REVIEW ثبت شد.";
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void Close_Click(object sender,RoutedEventArgs e){if (RequestClose != null) RequestClose(this, EventArgs.Empty);}
    }
}