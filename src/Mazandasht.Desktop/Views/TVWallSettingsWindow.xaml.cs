using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class TVWallSettingsWindow : Window
    {
        private DashboardProfileSettings _settings;

        public TVWallSettingsWindow()
        {
            InitializeComponent();
            _settings = DashboardProfileService.Load();
            RotationBox.ItemsSource = new[] { 5, 10, 15, 30, 60, 120 };
            RotationBox.SelectedItem = _settings.RotationSeconds;
            AutoRotateBox.IsChecked = _settings.AutoRotate;
            SetPage(OpsBox, "ops"); SetPage(SortingBox, "sorting"); SetPage(PartnerBox, "partner");
            SetPage(FinanceBox, "finance"); SetPage(InventoryBox, "inventory"); SetPage(ChequesBox, "cheques");
            SetPage(WorkforceBox, "workforce"); SetPage(RiceBox, "rice"); SetPage(MarketBox, "market");
            NerkhAraBox.IsChecked = _settings.EnableNerkhAra;
            FrankfurterBox.IsChecked = _settings.EnableFrankfurter;
            TablooBox.IsChecked = _settings.EnableTabloo;
            CustomBox.IsChecked = _settings.EnableCustom;
            CustomEndpointBox.Text = _settings.CustomEndpoint;
            CustomPricePathBox.Text = _settings.CustomPricePath;
            CustomTimestampPathBox.Text = _settings.CustomTimestampPath;
            CustomSymbolBox.Text = _settings.CustomSymbol;
            CustomNameBox.Text = _settings.CustomName;
            CustomUnitBox.Text = _settings.CustomUnit;
        }

        private void SetPage(CheckBox box, string page) { box.IsChecked = _settings.EnabledPages.Contains(page); }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var pages = new List<string>();
                AddPage(pages, OpsBox, "ops"); AddPage(pages, SortingBox, "sorting");
                AddPage(pages, PartnerBox, "partner"); AddPage(pages, FinanceBox, "finance");
                AddPage(pages, InventoryBox, "inventory"); AddPage(pages, ChequesBox, "cheques");
                AddPage(pages, WorkforceBox, "workforce"); AddPage(pages, RiceBox, "rice");
                AddPage(pages, MarketBox, "market");

                _settings.RotationSeconds = Convert.ToInt32(RotationBox.SelectedItem);
                _settings.AutoRotate = AutoRotateBox.IsChecked == true;
                _settings.EnabledPages = pages;
                _settings.EnableNerkhAra = NerkhAraBox.IsChecked == true;
                _settings.EnableFrankfurter = FrankfurterBox.IsChecked == true;
                _settings.EnableTabloo = TablooBox.IsChecked == true;
                _settings.EnableCustom = CustomBox.IsChecked == true;
                _settings.CustomEndpoint = CustomEndpointBox.Text.Trim();
                _settings.CustomPricePath = CustomPricePathBox.Text.Trim();
                _settings.CustomTimestampPath = CustomTimestampPathBox.Text.Trim();
                _settings.CustomSymbol = CustomSymbolBox.Text.Trim();
                _settings.CustomName = CustomNameBox.Text.Trim();
                _settings.CustomUnit = CustomUnitBox.Text.Trim();

                DashboardProfileService.Save(_settings);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "تنظیمات TV Wall", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static void AddPage(ICollection<string> pages, CheckBox box, string id)
        {
            if (box.IsChecked == true) pages.Add(id);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}
