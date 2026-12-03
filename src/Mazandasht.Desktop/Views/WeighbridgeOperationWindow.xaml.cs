using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WeighbridgeOperationWindow : UserControl
    {
        private WeighbridgeReadingEventArgs _loadedReading;
        private WeighbridgeReadingEventArgs _emptyReading;
        private WeighbridgeReadingEventArgs _singleReading;
        private bool _settingText;

        public event EventHandler RequestClose;
        public event EventHandler TicketSaved;
        public string CreatedTicketNo { get; private set; }

        public WeighbridgeOperationWindow()
        {
            InitializeComponent();
            ModeBox.SelectedIndex = 0;
            DirectionBox.SelectedIndex = 0;
            DateBox.SelectedDate = DateTime.Today;
            TimeBox.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            LoadLookups();
            UpdateDeviceStatus();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void LoadLookups()
        {
            PartyBox.ItemsSource = Database.GetParties();
            ProductBox.ItemsSource = MasterDataService.GetProducts();
            DriverBox.ItemsSource = Database.GetParties();
            if (PartyBox.Items.Count > 0) PartyBox.SelectedIndex = 0;
            if (ProductBox.Items.Count > 0) ProductBox.SelectedIndex = 0;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            WeighbridgeRuntime.ReadingReceived -= Runtime_ReadingReceived;
            WeighbridgeRuntime.Faulted -= Runtime_Faulted;
            WeighbridgeRuntime.ReadingReceived += Runtime_ReadingReceived;
            WeighbridgeRuntime.Faulted += Runtime_Faulted;
            UpdateDeviceStatus();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            WeighbridgeRuntime.ReadingReceived -= Runtime_ReadingReceived;
            WeighbridgeRuntime.Faulted -= Runtime_Faulted;
        }

        private void Runtime_ReadingReceived(object sender, WeighbridgeReadingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() => {
                LiveWeightText.Text = e.WeightKg.ToString("N2", CultureInfo.GetCultureInfo("fa-IR")) + " kg";
                DeviceStatusText.Text = e.IsStable ? "وزن پایدار؛ امکان ثبت قرائت وجود دارد." : "وزن ناپایدار؛ منتظر تثبیت باشید.";
                UpdateDirectNet();
            }));
        }

        private void Runtime_Faulted(object sender, WeighbridgeFaultEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateDeviceStatus));
        }

        private void UpdateDeviceStatus()
        {
            DeviceStatusText.Text = WeighbridgeRuntime.StatusText;
            var latest = WeighbridgeRuntime.LatestReading;
            if (latest != null) LiveWeightText.Text = latest.WeightKg.ToString("N2", CultureInfo.GetCultureInfo("fa-IR")) + " kg";
        }

        private void RefreshDevice_Click(object sender, RoutedEventArgs e) { UpdateDeviceStatus(); }

        private void ModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DirectPanel == null || IndirectPanel == null || ModeBox.SelectedIndex < 0) return;
            bool direct = ModeBox.SelectedIndex == 0;
            DirectPanel.Visibility = direct ? Visibility.Visible : Visibility.Collapsed;
            IndirectPanel.Visibility = direct ? Visibility.Collapsed : Visibility.Visible;
            UpdateDirectNet();
        }

        private void CaptureLoaded_Click(object sender, RoutedEventArgs e) { CaptureLive(LoadedBox, ref _loadedReading); UpdateDirectNet(); }
        private void CaptureEmpty_Click(object sender, RoutedEventArgs e) { CaptureLive(EmptyBox, ref _emptyReading); UpdateDirectNet(); }
        private void CaptureSingle_Click(object sender, RoutedEventArgs e) { CaptureLive(SingleBox, ref _singleReading); }

        private void CaptureLive(TextBox target, ref WeighbridgeReadingEventArgs destination)
        {
            WeighbridgeReadingEventArgs reading;
            if (!WeighbridgeRuntime.TryGetFreshStableReading(out reading))
            {
                ErrorText.Text = "قرائت پایدار و تازه دریافت نشده است. اتصال دستگاه و وضعیت ثبات را بررسی کنید.";
                return;
            }
            _settingText = true;
            target.Text = reading.WeightKg.ToString(CultureInfo.InvariantCulture);
            _settingText = false;
            destination = reading;
            ErrorText.Text = "";
        }

        private void LoadedBox_TextChanged(object sender, TextChangedEventArgs e) { if (!_settingText) _loadedReading = null; UpdateDirectNet(); }
        private void EmptyBox_TextChanged(object sender, TextChangedEventArgs e) { if (!_settingText) _emptyReading = null; UpdateDirectNet(); }
        private void SingleBox_TextChanged(object sender, TextChangedEventArgs e) { if (!_settingText) _singleReading = null; }

        private void UpdateDirectNet()
        {
            if (DirectNetText == null) return;
            decimal gross, tare;
            if (TryParseWeight(LoadedBox.Text, out gross) && TryParseWeight(EmptyBox.Text, out tare) && gross >= tare)
                DirectNetText.Text = "خالص محاسبه‌شده: " + (gross - tare).ToString("N2", CultureInfo.GetCultureInfo("fa-IR")) + " kg";
            else DirectNetText.Text = "خالص محاسبه‌شده: — kg";
        }

        private void AddParty_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PartyQuickAddWindow { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                PartyBox.ItemsSource = Database.GetParties();
                DriverBox.ItemsSource = Database.GetParties();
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
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("طرف حساب را انتخاب کنید.");
                if (ProductBox.SelectedValue == null) throw new InvalidOperationException("محصول را انتخاب کنید.");
                int baskets;
                if (!int.TryParse(NormalizeDigits(BasketCountBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out baskets) || baskets < 0)
                    throw new ArgumentException("تعداد سبد باید عدد صحیح نامنفی باشد.");
                DateTime time;
                if (!DateTime.TryParseExact(NormalizeDigits(TimeBox.Text), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
                    throw new ArgumentException("ساعت را با قالب HH:mm وارد کنید؛ مانند 17:45.");
                DateTime operationAt = (DateBox.SelectedDate ?? DateTime.Today).Date.Add(time.TimeOfDay);
                var settings = WeighbridgeSettingsService.Load();
                var input = new WeighbridgeOperationInput {
                    PartyId = Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture),
                    ProductId = Convert.ToInt32(ProductBox.SelectedValue, CultureInfo.InvariantCulture),
                    Direction = ((ComboBoxItem)DirectionBox.SelectedItem).Tag.ToString(),
                    Mode = ModeBox.SelectedIndex == 0 ? WeighbridgeEntryMode.Direct : WeighbridgeEntryMode.Indirect,
                    BasketCount = baskets,
                    OperationAt = operationAt,
                    Notes = NotesBox.Text
                };

                if (input.Mode == WeighbridgeEntryMode.Direct)
                {
                    input.PlateNumber = PlateBox.Text;
                    input.DriverPartyId = DriverBox.SelectedValue == null ? (int?)null :
                        Convert.ToInt32(DriverBox.SelectedValue, CultureInfo.InvariantCulture);
                    input.Loaded = BuildReading(LoadedBox.Text, _loadedReading, settings.DeviceCode);
                    input.Empty = BuildReading(EmptyBox.Text, _emptyReading, settings.DeviceCode);
                }
                else input.Single = BuildReading(SingleBox.Text, _singleReading, settings.DeviceCode);

                CreatedTicketNo = WeighbridgeService.CreateOperation(input);
                ErrorText.Text = "قبض " + CreatedTicketNo + " با وضعیت REVIEW ثبت شد.";
                if (TicketSaved != null) TicketSaved(this, EventArgs.Empty);
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (RequestClose != null) RequestClose(this, EventArgs.Empty);
        }

        private static WeighbridgeReadingInput BuildReading(string value, WeighbridgeReadingEventArgs hardware, string deviceCode)
        {
            decimal weight;
            if (!TryParseWeight(value, out weight)) throw new ArgumentException("وزن واردشده عدد معتبر نیست.");
            return new WeighbridgeReadingInput {
                WeightKg = weight,
                Source = hardware == null ? WeighbridgeReadingSource.Manual : WeighbridgeReadingSource.Hardware,
                IsStable = hardware == null || hardware.IsStable,
                CapturedAt = hardware == null ? DateTime.Now : hardware.CapturedAt,
                RawPayload = hardware == null ? "MANUAL" : hardware.RawLine,
                DeviceCode = hardware == null ? null : deviceCode
            };
        }

        private static bool TryParseWeight(string value, out decimal result)
        {
            return decimal.TryParse(NormalizeDigits(value), NumberStyles.Number,
                CultureInfo.InvariantCulture, out result) && result >= 0m;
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
    }
}