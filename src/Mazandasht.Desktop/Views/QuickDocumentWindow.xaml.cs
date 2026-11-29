using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class QuickDocumentWindow : Window
    {
        public int CreatedDocumentId { get; private set; }

        public QuickDocumentWindow()
        {
            InitializeComponent();
            PartyBox.ItemsSource = Database.GetParties();
            TypeBox.SelectedIndex = 0;
        }

        private static string NormalizeDigits(string value)
        {
            if (value == null) return "";
            const string fa = "۰۱۲۳۴۵۶۷۸۹";
            const string ar = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                value = value.Replace(fa[i], (char)('0' + i));
                value = value.Replace(ar[i], (char)('0' + i));
            }
            return value.Replace(",", "").Replace("٬", "").Trim();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var selected = TypeBox.SelectedItem as ComboBoxItem;
                if (selected == null) throw new InvalidOperationException("نوع سند را انتخاب کنید.");
                long amount;
                if (!long.TryParse(NormalizeDigits(AmountBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) || amount < 0)
                    throw new ArgumentException("مبلغ باید عدد صحیح و نامنفی به ریال باشد.");
                int? partyId = PartyBox.SelectedValue == null ? (int?)null : Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture);
                CreatedDocumentId = DocumentService.CreateReviewDocument(Convert.ToString(selected.Tag), DateTime.Now, partyId, amount, NotesBox.Text);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
