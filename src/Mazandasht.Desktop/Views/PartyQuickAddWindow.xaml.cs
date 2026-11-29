using System;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class PartyQuickAddWindow : Window
    {
        public string CreatedCode { get; private set; }
        public PartyQuickAddWindow() { InitializeComponent(); NameBox.Focus(); }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                CreatedCode = Database.CreateParty(NameBox.Text, NationalIdBox.Text, PhoneBox.Text, AddressBox.Text);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
