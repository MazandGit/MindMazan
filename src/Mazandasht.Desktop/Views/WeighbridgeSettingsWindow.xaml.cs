using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WeighbridgeSettingsWindow : Window
    {
        public WeighbridgeSettingsWindow()
        {
            InitializeComponent();
            LoadSettings();
        }

        private void LoadSettings()
        {
            var s = WeighbridgeSettingsService.Load();
            EnabledBox.IsChecked = s.Enabled;
            PortBox.Text = s.PortName;
            BaudBox.Text = s.BaudRate.ToString(CultureInfo.InvariantCulture);
            DataBitsBox.Text = s.DataBits.ToString(CultureInfo.InvariantCulture);
            SelectCombo(ParityBox, s.ParityName);
            SelectCombo(StopBitsBox, s.StopBitsName);
            SelectCombo(EncodingBox, s.EncodingName);
            RegexBox.Text = s.RegexPattern;
            WeightGroupBox.Text = s.WeightGroupName;
            StableTokenBox.Text = s.StableToken;
            DecimalSeparatorBox.Text = s.DecimalSeparator;
            MultiplierBox.Text = s.UnitMultiplierToKg.ToString(CultureInfo.InvariantCulture);
            StableSamplesBox.Text = s.StableSamples.ToString(CultureInfo.InvariantCulture);
            StableToleranceBox.Text = s.StableToleranceKg.ToString(CultureInfo.InvariantCulture);
            DeviceCodeBox.Text = s.DeviceCode;
            ProtocolNameBox.Text = s.ProtocolName;
            StatusText.Text = WeighbridgeRuntime.StatusText;
        }

        private static void SelectCombo(ComboBox combo, string value)
        {
            foreach (ComboBoxItem item in combo.Items)
                if (string.Equals(Convert.ToString(item.Content), value, StringComparison.OrdinalIgnoreCase))
                { combo.SelectedItem = item; return; }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private WeighbridgeSettings ReadSettings(bool enabled)
        {
            int baud, bits, stableSamples;
            decimal multiplier, tolerance;
            if (!int.TryParse(Normalize(BaudBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out baud))
                throw new ArgumentException("Baud Rate نامعتبر است.");
            if (!int.TryParse(Normalize(DataBitsBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out bits))
                throw new ArgumentException("Data Bits نامعتبر است.");
            if (!int.TryParse(Normalize(StableSamplesBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out stableSamples))
                throw new ArgumentException("تعداد نمونه پایدار نامعتبر است.");
            if (!decimal.TryParse(Normalize(MultiplierBox.Text), NumberStyles.Number, CultureInfo.InvariantCulture, out multiplier))
                throw new ArgumentException("ضریب تبدیل نامعتبر است.");
            if (!decimal.TryParse(Normalize(StableToleranceBox.Text), NumberStyles.Number, CultureInfo.InvariantCulture, out tolerance))
                throw new ArgumentException("تلورانس ثبات نامعتبر است.");

            return new WeighbridgeSettings {
                Enabled = enabled,
                PortName = PortBox.Text.Trim(),
                BaudRate = baud,
                DataBits = bits,
                ParityName = ((ComboBoxItem)ParityBox.SelectedItem).Content.ToString(),
                StopBitsName = ((ComboBoxItem)StopBitsBox.SelectedItem).Content.ToString(),
                EncodingName = ((ComboBoxItem)EncodingBox.SelectedItem).Content.ToString(),
                RegexPattern = RegexBox.Text,
                WeightGroupName = WeightGroupBox.Text,
                StableToken = StableTokenBox.Text,
                DecimalSeparator = DecimalSeparatorBox.Text,
                UnitMultiplierToKg = multiplier,
                StableSamples = stableSamples,
                StableToleranceKg = tolerance,
                DeviceCode = DeviceCodeBox.Text,
                ProtocolName = ProtocolNameBox.Text.Trim()
            };
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                WeighbridgeSettingsService.Save(ReadSettings(EnabledBox.IsChecked == true));
                WeighbridgeRuntime.Restart();
                StatusText.Text = WeighbridgeRuntime.StatusText;
                ErrorText.Text = "";
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void Disable_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                EnabledBox.IsChecked = false;
                WeighbridgeSettingsService.Save(ReadSettings(false));
                WeighbridgeRuntime.Stop();
                StatusText.Text = "دستگاه غیرفعال شد؛ ورود دستی همچنان فعال است.";
                ErrorText.Text = "";
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }

        private static string Normalize(string value)
        {
            if (value == null) return "";
            const string fa = "۰۱۲۳۴۵۶۷۸۹";
            const string ar = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                value = value.Replace(fa[i], (char)('0' + i));
                value = value.Replace(ar[i], (char)('0' + i));
            }
            return value.Trim();
        }
    }
}