using System;
using System.Globalization;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class BankAccountQuickAddWindow : Window
    {
        public int CreatedAccountId { get; private set; }

        public BankAccountQuickAddWindow()
        {
            InitializeComponent();
            BankBox.ItemsSource = Database.GetBanks();
            if (BankBox.Items.Count > 0) BankBox.SelectedIndex = 0;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (BankBox.SelectedValue == null) throw new InvalidOperationException("بانک را انتخاب کنید.");
                CreatedAccountId = BankAccountService.Create(
                    Convert.ToInt32(BankBox.SelectedValue, CultureInfo.InvariantCulture),
                    TitleBox.Text, AccountNumberBox.Text, CardNumberBox.Text, ShebaBox.Text);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}