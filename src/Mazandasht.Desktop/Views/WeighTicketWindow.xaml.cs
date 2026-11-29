using System;
using System.Globalization;
using System.Windows;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WeighTicketWindow : Window
    {
        public string CreatedTicketNo { get; private set; }

        public WeighTicketWindow()
        {
            InitializeComponent();
            DateBox.SelectedDate = DateTime.Today;
            TimeBox.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            LoadLookups();
        }

        private void LoadLookups()
        {
            PartyBox.ItemsSource = Database.GetParties();
            ProductBox.ItemsSource = MasterDataService.GetProducts();
            if (PartyBox.Items.Count > 0) PartyBox.SelectedIndex = 0;
            if (ProductBox.Items.Count > 0) ProductBox.SelectedIndex = 0;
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
            return value.Replace("٬", "").Replace(",", "").Trim();
        }

        private static decimal ParseWeight(string value, string field)
        {
            decimal result;
            if (!decimal.TryParse(NormalizeDigits(value), NumberStyles.Number, CultureInfo.InvariantCulture, out result))
                throw new ArgumentException(field + " باید عدد معتبر باشد.");
            return result;
        }

        private decimal GetNet()
        {
            return Mazandasht.Core.Domain.WeightMath.Net(ParseWeight(GrossBox.Text, "وزن ناخالص"), ParseWeight(TareBox.Text, "وزن تار"));
        }

        private void Calculate_Click(object sender, RoutedEventArgs e)
        {
            try { NetPreviewText.Text = GetNet().ToString("0.###", CultureInfo.InvariantCulture) + " kg"; ErrorText.Text = ""; }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void AddParty_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PartyQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                PartyBox.ItemsSource = Database.GetParties();
                foreach (PartyRow row in PartyBox.Items)
                    if (row.Code == dialog.CreatedCode) { PartyBox.SelectedValue = row.Id; break; }
            }
        }

        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ProductQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                ProductBox.ItemsSource = MasterDataService.GetProducts();
                foreach (CatalogRow row in ProductBox.Items)
                    if (row.Code == dialog.CreatedCode) { ProductBox.SelectedValue = row.Id; break; }
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("طرف حساب را انتخاب کنید یا همان‌جا تعریف کنید.");
                if (ProductBox.SelectedValue == null) throw new InvalidOperationException("محصول را انتخاب کنید یا همان‌جا تعریف کنید.");
                var date = DateBox.SelectedDate ?? DateTime.Today;
                DateTime time;
                if (!DateTime.TryParseExact(NormalizeDigits(TimeBox.Text), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
                    throw new ArgumentException("ساعت را با قالب HH:mm وارد کنید؛ مانند 17:45.");
                var ticketDate = date.Date.Add(time.TimeOfDay);
                decimal gross = ParseWeight(GrossBox.Text, "وزن ناخالص");
                decimal tare = ParseWeight(TareBox.Text, "وزن تار");
                CreatedTicketNo = WeighbridgeService.CreateTicket(
                    Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture),
                    Convert.ToInt32(ProductBox.SelectedValue, CultureInfo.InvariantCulture),
                    VehicleBox.Text, DriverBox.Text, gross, tare, ticketDate, NotesBox.Text);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
