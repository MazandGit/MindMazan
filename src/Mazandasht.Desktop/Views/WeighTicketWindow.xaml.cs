using System;
using System.Globalization;
using System.Windows;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WeighTicketWindow : DeskPage
    {
        public string CreatedTicketNo { get; private set; }

        public WeighTicketWindow()
        {
            InitializeComponent();
            if (InvoiceSchemaService.IsCurrent)
            {
                DirectionBox.SelectedIndex = -1;
                DirectionBox.IsEnabled = true;
            }
            else
            {
                DirectionBox.SelectedIndex = 2;
                DirectionBox.IsEnabled = false;
                DirectionWarning.Visibility = Visibility.Visible;
            }
            DateBox.SelectedDate = DateTime.Today;
            TimeBox.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            RoundingModeBox.SelectedIndex = 0;
            RoundingDirectionBox.SelectedIndex = 0;
            RoundingDecimalPlacesBox.Text = "2";
            RoundingStepBox.Text = "5";
            LoadLookups();
        }

        private WeighTicketRow editing;
        public event EventHandler Saved;
        public void SetRow(WeighTicketRow row, bool edit)
        {
            editing=edit?row:null;
            PartyBox.SelectedValue=row.PartyId;ProductBox.SelectedValue=row.ProductId;
            VehicleBox.Text=row.VehicleNo;DriverBox.Text=row.DriverName;NotesBox.Text=row.Notes;
            GrossBox.Text=row.GrossKg.ToString(CultureInfo.InvariantCulture);TareBox.Text=row.TareKg.ToString(CultureInfo.InvariantCulture);
            DateTime stamp=edit?DateTime.Parse(row.RawDate,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind):DateTime.Now;
            DateBox.SelectedDate=stamp.Date;TimeBox.Text=stamp.ToString("HH:mm");
            DirectionBox.SelectedIndex=row.Direction=="ورود"?0:row.Direction=="خروج"?1:2;
            foreach(System.Windows.Controls.ComboBoxItem item in RoundingModeBox.Items) if(Convert.ToString(item.Tag)==row.RoundingMode) RoundingModeBox.SelectedItem=item;
            foreach(System.Windows.Controls.ComboBoxItem item in RoundingDirectionBox.Items) if(Convert.ToString(item.Tag)==row.RoundingDirection) RoundingDirectionBox.SelectedItem=item;
            RoundingDecimalPlacesBox.Text=row.RoundingDecimalPlaces.ToString();RoundingStepBox.Text=row.RoundingStepKg.ToString(CultureInfo.InvariantCulture);
            ErrorText.Text=edit?"اصلاح قبض "+row.DocumentNo:"تکرار قبض در ردیف جدید";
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

        private Mazandasht.Core.Domain.WeightRoundingPolicy ReadRoundingPolicy()
        {
            var modeItem = RoundingModeBox.SelectedItem as System.Windows.Controls.ComboBoxItem;
            var directionItem = RoundingDirectionBox.SelectedItem as System.Windows.Controls.ComboBoxItem;
            if (modeItem == null || directionItem == null) throw new InvalidOperationException("روش و جهت گردکردن را انتخاب کنید.");
            Mazandasht.Core.Domain.WeightRoundingMode mode;
            Mazandasht.Core.Domain.WeightRoundingDirection direction;
            if (!Enum.TryParse(Convert.ToString(modeItem.Tag, CultureInfo.InvariantCulture), true, out mode))
                throw new ArgumentException("روش گردکردن معتبر نیست.");
            if (!Enum.TryParse(Convert.ToString(directionItem.Tag, CultureInfo.InvariantCulture), true, out direction))
                throw new ArgumentException("جهت گردکردن معتبر نیست.");
            int decimalPlaces = 2;
            decimal step = 1m;
            if (mode == Mazandasht.Core.Domain.WeightRoundingMode.DecimalPlaces
                && !int.TryParse(NormalizeDigits(RoundingDecimalPlacesBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out decimalPlaces))
                throw new ArgumentException("تعداد رقم اعشار باید عدد صحیح باشد.");
            if (mode == Mazandasht.Core.Domain.WeightRoundingMode.Step)
                step = ParseWeight(RoundingStepBox.Text, "گام گردکردن");
            return new Mazandasht.Core.Domain.WeightRoundingPolicy {
                Mode = mode, Direction = direction, DecimalPlaces = decimalPlaces, StepKg = step
            };
        }

        private decimal GetNetBeforeRounding()
        {
            return Mazandasht.Core.Domain.WeightMath.Net(ParseWeight(GrossBox.Text, "وزن ناخالص"), ParseWeight(TareBox.Text, "وزن تار"));
        }

        private decimal GetNet()
        {
            return Mazandasht.Core.Domain.WeightMath.ApplyRounding(GetNetBeforeRounding(), ReadRoundingPolicy());
        }

        private void RoundingModeBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (RoundingModeBox == null || RoundingDecimalPlacesBox == null || RoundingStepBox == null) return;
            var item = RoundingModeBox.SelectedItem as System.Windows.Controls.ComboBoxItem;
            string mode = item == null ? "None" : Convert.ToString(item.Tag, CultureInfo.InvariantCulture);
            RoundingDecimalPlacesBox.IsEnabled = mode == "DecimalPlaces";
            RoundingStepBox.IsEnabled = mode == "Step";
        }

        private void Calculate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                decimal raw = GetNetBeforeRounding();
                decimal final = Mazandasht.Core.Domain.WeightMath.ApplyRounding(raw, ReadRoundingPolicy());
                NetPreviewText.Text = "قبل: " + raw.ToString("0.######", CultureInfo.InvariantCulture)
                    + "  ←  نهایی: " + final.ToString("0.######", CultureInfo.InvariantCulture) + " kg";
                ErrorText.Text = "";
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void AddParty_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PartyQuickAddWindow { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                PartyBox.ItemsSource = Database.GetParties();
                foreach (PartyRow row in PartyBox.Items)
                    if (row.Code == dialog.CreatedCode) { PartyBox.SelectedValue = row.Id; break; }
            }
        }

        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ProductQuickAddWindow { Owner = Window.GetWindow(this) };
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
                var directionItem = DirectionBox.SelectedItem as System.Windows.Controls.ComboBoxItem;
                if (directionItem == null) throw new InvalidOperationException("جهت عملیات باسکول را انتخاب کنید.");
                Mazandasht.Core.Domain.WeighTicketDirection direction;
                if (!Enum.TryParse(Convert.ToString(directionItem.Tag, CultureInfo.InvariantCulture), true, out direction))
                    throw new InvalidOperationException("جهت عملیات معتبر نیست.");
                if (InvoiceSchemaService.IsCurrent && direction == Mazandasht.Core.Domain.WeighTicketDirection.Unclassified)
                    throw new InvalidOperationException("پس از مهاجرت، جهت ورود یا خروج باید مشخص شود.");
                if (!InvoiceSchemaService.IsCurrent && direction != Mazandasht.Core.Domain.WeighTicketDirection.Unclassified)
                    throw new InvalidOperationException("ابتدا مدیر باید مهاجرت ساختار را تأیید کند.");
                var roundingPolicy = ReadRoundingPolicy();
                CreatedTicketNo = WeighbridgeService.CreateTicket(
                    Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture),
                    Convert.ToInt32(ProductBox.SelectedValue, CultureInfo.InvariantCulture),
                    VehicleBox.Text, DriverBox.Text, gross, tare, ticketDate, NotesBox.Text, roundingPolicy, direction, editing);
                editing=null; GrossBox.Clear(); TareBox.Clear(); NotesBox.Clear(); NetPreviewText.Text="—"; ErrorText.Text="قبض "+CreatedTicketNo+" ثبت شد."; Saved?.Invoke(this,EventArgs.Empty);
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
