using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class AccountingWorkbenchWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler FinanceRequested;
        public event EventHandler DataChanged;
        public AccountingWorkbenchWindow()
        {
            InitializeComponent();
            FromDateBox.SelectedDate=DateTime.Today.AddDays(-30);ToDateBox.SelectedDate=DateTime.Today;
            AccountTypeBox.SelectedIndex=0;NormalSideBox.SelectedIndex=0;AmountSourceBox.SelectedIndex=0;
            RefreshUnposted();LoadAccounts();
        }
        private void RefreshUnposted_Click(object sender,RoutedEventArgs e){try{RefreshUnposted();}catch(Exception ex){StatusText.Text=ex.Message;}}
        private void RefreshUnposted(){UnpostedGrid.ItemsSource=AccountingPostingService.GetApprovedUnposted();}
        private void LoadAccounts()
        {
            var accounts=PostingRuleAdminService.GetPostableAccounts();
            DebitAccountBox.ItemsSource=accounts;CreditAccountBox.ItemsSource=accounts;
            if(accounts.Count>0){DebitAccountBox.SelectedIndex=0;CreditAccountBox.SelectedIndex=accounts.Count>1?1:0;}
        }
        private void CreateAccount_Click(object sender,RoutedEventArgs e)
        {
            try{
                string type=((ComboBoxItem)AccountTypeBox.SelectedItem).Tag.ToString();
                string side=((ComboBoxItem)NormalSideBox.SelectedItem).Tag.ToString();
                int id=PostingRuleAdminService.CreateAccount(AccountCodeBox.Text,AccountTitleBox.Text,type,side);
                LoadAccounts();StatusText.Text="حساب با شناسه "+id+" تعریف شد.";
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void CreateRule_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(DebitAccountBox.SelectedValue==null||CreditAccountBox.SelectedValue==null)throw new InvalidOperationException("دو حساب متفاوت انتخاب کنید.");
                string source=((ComboBoxItem)AmountSourceBox.SelectedItem).Tag.ToString();
                PostingRuleAdminService.CreateSimpleApprovedRule(RuleTypeBox.Text,RuleTitleBox.Text,
                    Convert.ToInt32(DebitAccountBox.SelectedValue,CultureInfo.InvariantCulture),
                    Convert.ToInt32(CreditAccountBox.SelectedValue,CultureInfo.InvariantCulture),source);
                StatusText.Text="قاعده Posting ثبت و با تأیید مدیر فعال شد.";
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void PostSelected_Click(object sender,RoutedEventArgs e)
        {
            var row=UnpostedGrid.SelectedItem as PendingDocumentRow;
            if(row==null){StatusText.Text="ابتدا سند را انتخاب کنید.";return;}
            if(MessageBox.Show("سند "+row.DocumentNo+" در دفتر کل قطعی شود؟","Posting",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{var result=AccountingPostingService.PostApprovedDocument(row.Id);StatusText.Text="سند روزنامه "+result.EntryNo+" ثبت شد؛ بدهکار و بستانکار هر دو "+result.DebitRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" ریال.";RefreshUnposted();if (DataChanged != null) DataChanged(this, EventArgs.Empty);}
            catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void LoadLedger_Click(object sender,RoutedEventArgs e)
        {
            try{LedgerGrid.ItemsSource=AccountingPostingService.GetGeneralLedger(FromDateBox.SelectedDate??DateTime.Today.AddDays(-30),ToDateBox.SelectedDate??DateTime.Today,AccountFilterBox.Text);}
            catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void Finance_Click(object sender,RoutedEventArgs e){if (FinanceRequested != null) FinanceRequested(this, EventArgs.Empty);}
        private void Close_Click(object sender,RoutedEventArgs e){if (RequestClose != null) RequestClose(this, EventArgs.Empty);}
    }
}