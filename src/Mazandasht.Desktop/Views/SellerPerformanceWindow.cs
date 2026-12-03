using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Mazandasht.Desktop.Services;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Views
{
    /// <summary>Operational analytics window for barforosh counterparties.</summary>
    public sealed class SellerPerformanceWindow : Window
    {
        private readonly DatePicker _fromDate;
        private readonly DatePicker _toDate;
        private readonly DataGrid _grid;
        private readonly TextBlock _status;
        private readonly TextBlock _sellerCount;
        private readonly TextBlock _invoiceCount;
        private readonly TextBlock _grossSales;
        private readonly TextBlock _variance;
        private readonly TextBlock _openBalance;
        private readonly TextBlock _pendingCheques;
        private readonly ComboBox _rangePreset;
        private bool _updatingDates;

        public SellerPerformanceWindow()
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("گزارش عملکرد بارفروشان و مانده‌های مالی فقط برای مدیر مجاز است.");
            Title = "تحلیل عملکرد بارفروشان";
            Width = 1480;
            Height = 860;
            MinWidth = 1120;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FlowDirection = FlowDirection.RightToLeft;
            Background = new SolidColorBrush(Color.FromRgb(246, 248, 251));

            var root = new DockPanel { Margin = new Thickness(18) };
            var header = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 12) };
            var heading = new TextBlock
            {
                Text = "تحلیل عملکرد بارفروشان",
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 48, 68))
            };
            var subtitle = new TextBlock
            {
                Text = "مقایسه فروش ناخالص، کمیسیون، صافی، مغایرت اعلامی، مانده باز و چک‌های در انتظار وصول",
                FontSize = 12,
                Foreground = Brushes.DimGray,
                Margin = new Thickness(0, 4, 0, 12)
            };
            header.Children.Add(heading);
            header.Children.Add(subtitle);

            var filter = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            filter.Children.Add(new TextBlock { Text = "دوره", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _rangePreset = new ComboBox { Width = 145, Margin = new Thickness(0, 0, 10, 0) };
            AddRangePreset("امروز", DashboardDateRangeResolver.Today);
            AddRangePreset("دیروز", DashboardDateRangeResolver.Yesterday);
            AddRangePreset("۷ روز اخیر", DashboardDateRangeResolver.Last7Days);
            AddRangePreset("هفته جاری", DashboardDateRangeResolver.ThisWeek);
            AddRangePreset("هفته گذشته", DashboardDateRangeResolver.LastWeek);
            AddRangePreset("ماه جاری", DashboardDateRangeResolver.ThisMonth);
            AddRangePreset("ماه گذشته", DashboardDateRangeResolver.LastMonth);
            AddRangePreset("ابتدای دوره تا امروز", DashboardDateRangeResolver.PeriodToDate);
            AddRangePreset("بازه دلخواه", DashboardDateRangeResolver.Custom);
            _rangePreset.SelectionChanged += RangePreset_SelectionChanged;
            filter.Children.Add(_rangePreset);
            filter.Children.Add(new TextBlock { Text = "از تاریخ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _fromDate = new DatePicker { SelectedDate = DateTime.Today.AddDays(-6), Width = 135, Margin = new Thickness(0, 0, 10, 0) };
            _fromDate.SelectedDateChanged += DatePicker_SelectedDateChanged;
            filter.Children.Add(_fromDate);
            filter.Children.Add(new TextBlock { Text = "تا تاریخ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _toDate = new DatePicker { SelectedDate = DateTime.Today, Width = 135, Margin = new Thickness(0, 0, 10, 0) };
            _toDate.SelectedDateChanged += DatePicker_SelectedDateChanged;
            filter.Children.Add(_toDate);
            var apply = new Button { Content = "اعمال فیلتر", Padding = new Thickness(18, 7, 18, 7), Margin = new Thickness(0, 0, 8, 0) };
            apply.Click += (s, e) => LoadData();
            filter.Children.Add(apply);
            var account = new Button { Content = "گردش حساب بارفروش", Padding = new Thickness(14, 7, 14, 7) };
            account.Click += (s, e) => OpenSelectedAccount();
            filter.Children.Add(account);
            var products = new Button { Content = "تحلیل محصولات و قیمت", Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(8, 0, 0, 0) };
            products.Click += (s, e) => { var window = new ProductPerformanceWindow { Owner = this }; window.ShowDialog(); };
            filter.Children.Add(products);
            header.Children.Add(filter);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            _status = new TextBlock { Text = "فقط اسناد تأییدشده در شاخص‌ها لحاظ می‌شوند.", Foreground = Brushes.DimGray, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(_status);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new DockPanel();
            var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 2, Margin = new Thickness(0, 0, 0, 12) };
            _sellerCount = AddMetricCard(cards, "تعداد بارفروش فعال در بازه");
            _invoiceCount = AddMetricCard(cards, "تعداد فاکتورهای تأییدشده");
            _grossSales = AddMetricCard(cards, "جمع فروش ناخالص (ریال)");
            _variance = AddMetricCard(cards, "جمع قدرمطلق مغایرت (ریال)");
            _openBalance = AddMetricCard(cards, "مانده باز (ریال)");
            _pendingCheques = AddMetricCard(cards, "چک‌های در انتظار وصول (ریال)");
            DockPanel.SetDock(cards, Dock.Top);
            body.Children.Add(cards);

            _grid = new DataGrid
            {
                IsReadOnly = true,
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserSortColumns = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowHeaderWidth = 0,
                FontSize = 12,
                RowHeight = 34,
                Margin = new Thickness(0, 0, 0, 0)
            };
            AddColumn("کد", "PartyCode", 72);
            AddColumn("بارفروش", "PartyName", 170);
            AddColumn("فاکتور", "InvoiceCount", 72, "{0:N0}");
            AddColumn("وزن تخصیص‌یافته (kg)", "AllocatedWeightKg", 125, "{0:N2}");
            AddColumn("وزن قابل فروش (kg)", "SaleableWeightKg", 120, "{0:N2}");
            AddColumn("فروش ناخالص", "GrossSalesRial", 125, "{0:N0}");
            AddColumn("کمیسیون", "CommissionRial", 110, "{0:N0}");
            AddColumn("کرایه", "FreightRial", 100, "{0:N0}");
            AddColumn("سایر کسورات", "OtherDeductionsRial", 110, "{0:N0}");
            AddColumn("صافی سیستمی", "SystemNetRial", 125, "{0:N0}");
            AddColumn("صافی اعلامی", "DeclaredNetRial", 125, "{0:N0}");
            AddColumn("مغایرت خالص", "VarianceRial", 115, "{0:N0}");
            AddColumn("مغایرت قدرمطلق", "AbsoluteVarianceRial", 120, "{0:N0}");
            AddColumn("تعداد مغایرت", "VarianceCount", 90, "{0:N0}");
            AddColumn("موارد هشدار", "WarningCount", 88, "{0:N0}");
            AddColumn("مانده باز", "OpenBalanceRial", 115, "{0:N0}");
            AddColumn("فاکتور باز", "OpenInvoiceCount", 85, "{0:N0}");
            AddColumn("رسید در انتظار", "PendingReceiptRial", 115, "{0:N0}");
            AddColumn("چک وصول‌نشده", "ChequesPendingClearanceRial", 125, "{0:N0}");
            AddColumn("میانگین فی فروش", "AverageSaleRateRialPerKg", 125, "{0:N0}");
            body.Children.Add(_grid);
            root.Children.Add(body);
            Content = root;
            SelectDefaultRange();
            LoadData();
        }

        private void AddRangePreset(string label, string key)
        {
            _rangePreset.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        }

        private string SelectedRangePreset()
        {
            var item = _rangePreset.SelectedItem as ComboBoxItem;
            return item == null ? DashboardDateRangeResolver.Last7Days : Convert.ToString(item.Tag);
        }

        private void SelectDefaultRange()
        {
            string key = DashboardDateRangeResolver.Last7Days;
            try
            {
                var settings = DashboardProfileService.Load();
                key = DashboardDateRangeResolver.NormalizePreset(settings.DefaultDateRangePreset);
            }
            catch { /* Reports remain usable with the safe seven-day default. */ }

            foreach (ComboBoxItem item in _rangePreset.Items)
                if (string.Equals(Convert.ToString(item.Tag), key, StringComparison.OrdinalIgnoreCase))
                {
                    _rangePreset.SelectedItem = item;
                    break;
                }
            if (_rangePreset.SelectedItem == null) _rangePreset.SelectedIndex = 2;
            ApplyPresetToDates(false);
        }

        private void RangePreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_rangePreset == null || _fromDate == null || _toDate == null) return;
            ApplyPresetToDates(true);
        }

        private void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingDates || _rangePreset == null) return;
            foreach (ComboBoxItem item in _rangePreset.Items)
                if (string.Equals(Convert.ToString(item.Tag), DashboardDateRangeResolver.Custom, StringComparison.OrdinalIgnoreCase))
                {
                    _rangePreset.SelectedItem = item;
                    break;
                }
        }

        private void ApplyPresetToDates(bool reload)
        {
            string key = SelectedRangePreset();
            if (key == DashboardDateRangeResolver.Custom) return;
            try
            {
                DateTime periodStart;
                var settings = DashboardProfileService.Load();
                DateTime? start = DateTime.TryParseExact(settings.PeriodStartDateIso ?? "", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out periodStart) ? (DateTime?)periodStart : null;
                var range = DashboardDateRangeResolver.Resolve(key, DateTime.Today, start, null, null);
                _updatingDates = true;
                _fromDate.SelectedDate = range.FromDate;
                _toDate.SelectedDate = range.ToDate;
                _updatingDates = false;
                if (reload) LoadData();
            }
            catch (Exception ex)
            {
                _updatingDates = false;
                if (reload) MessageBox.Show(ex.Message, "بازه گزارش", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static TextBlock AddMetricCard(System.Windows.Controls.Primitives.UniformGrid host, string label)
        {
            var border = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(14)
            };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = Brushes.DimGray });
            var value = new TextBlock { Text = "—", FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(30, 48, 68)) };
            panel.Children.Add(value);
            border.Child = panel;
            host.Children.Add(border);
            return value;
        }

        private void AddColumn(string header, string path, double width, string format = null)
        {
            var binding = new Binding(path);
            if (!string.IsNullOrEmpty(format)) binding.StringFormat = format;
            _grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = binding, Width = new DataGridLength(width) });
        }

        private void LoadData()
        {
            if (!_fromDate.SelectedDate.HasValue || !_toDate.SelectedDate.HasValue)
            {
                MessageBox.Show("بازه تاریخ را کامل انتخاب کنید.", "مازندشت", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                if (SelectedRangePreset() == DashboardDateRangeResolver.PeriodToDate
                    || SelectedRangePreset() == DashboardDateRangeResolver.Custom)
                {
                    var settings = DashboardProfileService.Load();
                    DateTime periodStart;
                    DateTime? start = DateTime.TryParseExact(settings.PeriodStartDateIso ?? "", "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out periodStart) ? (DateTime?)periodStart : null;
                    DashboardDateRangeResolver.Resolve(SelectedRangePreset(), DateTime.Today, start,
                        _fromDate.SelectedDate, _toDate.SelectedDate);
                }
                var rows = SellerPerformanceService.GetPerformance(_fromDate.SelectedDate.Value, _toDate.SelectedDate.Value);
                _grid.ItemsSource = rows;
                var culture = CultureInfo.GetCultureInfo("fa-IR");
                var invoiceCount = rows.Sum(x => x.InvoiceCount);
                var gross = rows.Sum(x => x.GrossSalesRial);
                var variance = rows.Sum(x => x.AbsoluteVarianceRial);
                var open = rows.Sum(x => x.OpenBalanceRial);
                var cheques = rows.Sum(x => x.ChequesPendingClearanceRial);
                _sellerCount.Text = rows.Count.ToString("N0", culture);
                _invoiceCount.Text = invoiceCount.ToString("N0", culture);
                _grossSales.Text = gross.ToString("N0", culture);
                _variance.Text = variance.ToString("N0", culture);
                _openBalance.Text = open.ToString("N0", culture);
                _pendingCheques.Text = cheques.ToString("N0", culture);
                _status.Text = "بازه: " + _fromDate.SelectedDate.Value.ToString("yyyy/MM/dd", culture)
                    + " تا " + _toDate.SelectedDate.Value.ToString("yyyy/MM/dd", culture)
                    + "  ·  " + rows.Count.ToString("N0", culture) + " بارفروش  ·  "
                    + rows.Sum(x => x.WarningCount).ToString("N0", culture) + " مورد هشدار مغایرت";
            }
            catch (Exception ex)
            {
                MessageBox.Show("بارگذاری گزارش عملکرد بارفروشان ناموفق بود:\n" + ex.Message,
                    "مازندشت", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenSelectedAccount()
        {
            var selected = _grid.SelectedItem as SellerPerformanceRow;
            if (selected == null)
            {
                MessageBox.Show("ابتدا یک بارفروش را از جدول انتخاب کنید.", "مازندشت", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var window = new PartyAccountWindow(selected.PartyId) { Owner = this };
            window.ShowDialog();
        }
    }
}
