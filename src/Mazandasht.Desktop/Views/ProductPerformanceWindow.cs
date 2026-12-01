using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    /// <summary>Interactive, read-only product and price analytics based on approved seller invoices.</summary>
    public sealed class ProductPerformanceWindow : Window
    {
        private readonly ComboBox _rangePreset;
        private readonly DatePicker _fromDate;
        private readonly DatePicker _toDate;
        private readonly ComboBox _productBox;
        private readonly ComboBox _sellerBox;
        private readonly ComboBox _ticketBox;
        private readonly ComboBox _gradeBox;
        private readonly ComboBox _metricBox;
        private readonly ComboBox _chartBox;
        private readonly ComboBox _groupingBox;
        private readonly ContentControl _chartHost;
        private readonly DataGrid _grid;
        private readonly TextBlock _summary;
        private bool _updatingDates;

        public ProductPerformanceWindow()
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("تحلیل فروش، قیمت و اطلاعات طرف‌حساب فقط برای مدیر مجاز است.");
            Title = "تحلیل محصولات و قیمت فروش | مازندشت";
            Width = 1600;
            Height = 980;
            MinWidth = 1180;
            MinHeight = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FlowDirection = FlowDirection.RightToLeft;
            Background = Brush("#0B141B");
            Foreground = Brush("#EAF0F2");
            FontFamily = new FontFamily("Tahoma");

            var root = new DockPanel { Margin = new Thickness(18) };
            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock { Text = "تحلیل محصولات و قیمت فروش", FontSize = 25, FontWeight = FontWeights.Bold, Foreground = Brush("#EAF0F2") });
            header.Children.Add(new TextBlock { Text = "تحلیل فقط از فاکتورهای فروش تأییدشده؛ با امکان ردیابی محصول، درجه، بارفروش و شناسه خروجی باسکول",
                FontSize = 11, Foreground = Brush("#91A1AB"), Margin = new Thickness(0, 5, 0, 12) });

            var filters = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            _rangePreset = CreateCombo(145);
            AddPreset("امروز", DashboardDateRangeResolver.Today);
            AddPreset("دیروز", DashboardDateRangeResolver.Yesterday);
            AddPreset("۷ روز اخیر", DashboardDateRangeResolver.Last7Days);
            AddPreset("هفته جاری", DashboardDateRangeResolver.ThisWeek);
            AddPreset("هفته گذشته", DashboardDateRangeResolver.LastWeek);
            AddPreset("ماه جاری", DashboardDateRangeResolver.ThisMonth);
            AddPreset("ماه گذشته", DashboardDateRangeResolver.LastMonth);
            AddPreset("ابتدای دوره تا امروز", DashboardDateRangeResolver.PeriodToDate);
            AddPreset("بازه دلخواه", DashboardDateRangeResolver.Custom);
            _rangePreset.SelectionChanged += RangePreset_SelectionChanged;
            AddFilter(filters, "دوره", _rangePreset);

            _fromDate = new DatePicker { Width = 132, SelectedDate = DateTime.Today.AddDays(-6), Margin = new Thickness(4, 0, 8, 0) };
            _toDate = new DatePicker { Width = 132, SelectedDate = DateTime.Today, Margin = new Thickness(4, 0, 8, 0) };
            _fromDate.SelectedDateChanged += DatePicker_SelectedDateChanged;
            _toDate.SelectedDateChanged += DatePicker_SelectedDateChanged;
            AddFilter(filters, "از", _fromDate);
            AddFilter(filters, "تا", _toDate);

            _productBox = CreateCombo(190);
            _productBox.DisplayMemberPath = "Name";
            _productBox.SelectedValuePath = "Id";
            _productBox.SelectionChanged += ProductBox_SelectionChanged;
            AddFilter(filters, "محصول", _productBox);

            _gradeBox = CreateCombo(155);
            _gradeBox.DisplayMemberPath = "Name";
            _gradeBox.SelectedValuePath = "Value";
            AddFilter(filters, "درجه/سایز", _gradeBox);

            _sellerBox = CreateCombo(170);
            _sellerBox.DisplayMemberPath = "Name";
            _sellerBox.SelectedValuePath = "Id";
            _sellerBox.SelectionChanged += SellerBox_SelectionChanged;
            AddFilter(filters, "بارفروش", _sellerBox);

            _ticketBox = CreateCombo(230);
            _ticketBox.DisplayMemberPath = "Name";
            _ticketBox.SelectedValuePath = "Id";
            AddFilter(filters, "خروجی باسکول", _ticketBox);

            var secondRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            _metricBox = CreateCombo(190);
            AddChoice(_metricBox, "میانگین فی فروش • ریال/kg", "AVERAGE_PRICE");
            AddChoice(_metricBox, "فروش ناخالص • ریال", "GROSS_SALES");
            AddChoice(_metricBox, "وزن قابل فروش • kg", "SALEABLE_WEIGHT");
            AddChoice(_metricBox, "افت کل • kg", "TOTAL_LOSS");
            AddChoice(_metricBox, "درصد افت • %", "LOSS_PERCENT");
            AddChoice(_metricBox, "کمیسیون تخصیصی • ریال", "COMMISSION");
            AddChoice(_metricBox, "کرایه تخصیصی • ریال", "FREIGHT");
            AddChoice(_metricBox, "کرایه به ازای kg", "FREIGHT_PER_KG");
            AddChoice(_metricBox, "صافی سیستمی تخصیصی • ریال", "SYSTEM_NET");
            _metricBox.SelectedIndex = 0;
            AddFilter(secondRow, "شاخص", _metricBox);

            _chartBox = CreateCombo(130);
            AddChoice(_chartBox, "نمودار خطی", "LINE");
            AddChoice(_chartBox, "نمودار ستونی", "COLUMN");
            AddChoice(_chartBox, "نمودار میله‌ای", "BAR");
            _chartBox.SelectedIndex = 2;
            AddFilter(secondRow, "نوع نمودار", _chartBox);

            _groupingBox = CreateCombo(130);
            AddChoice(_groupingBox, "خودکار", "AUTO");
            AddChoice(_groupingBox, "روزانه", "DAY");
            AddChoice(_groupingBox, "هفتگی", "WEEK");
            AddChoice(_groupingBox, "ماهانه", "MONTH");
            _groupingBox.SelectedIndex = 0;
            AddFilter(secondRow, "گروه‌بندی", _groupingBox);

            var apply = new Button { Content = "اعمال فیلتر و تحلیل", Padding = new Thickness(20, 7, 20, 7),
                Background = Brush("#16865A"), Foreground = Brushes.White, Margin = new Thickness(10, 0, 0, 0) };
            apply.Click += (s, e) => LoadData();
            secondRow.Children.Add(apply);

            header.Children.Add(filters);
            header.Children.Add(secondRow);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _summary = new TextBlock { Text = "فقط داده‌های تأییدشده نمایش داده می‌شوند.", Foreground = Brush("#B9D98B"), FontSize = 11, TextWrapping = TextWrapping.Wrap };
            footer.Children.Add(_summary);
            footer.Children.Add(new TextBlock
            {
                Text = "تخصیص تحلیلی هزینه‌ها: کمیسیون و سایر کسورات بر مبنای سهم مبلغ فروش هر ریزمحصول و کرایه بر مبنای سهم وزن تخصیص‌یافته سرشکن می‌شود. این تخصیص صرفاً برای تحلیل است و سند فاکتور یا دفتر حسابداری را تغییر نمی‌دهد.",
                Foreground = Brush("#D8B36C"), FontSize = 10, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0)
            });
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(330) });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var chartBorder = new Border { Background = Brush("#111D26"), BorderBrush = Brush("#34434E"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 10) };
            _chartHost = new ContentControl();
            chartBorder.Child = _chartHost;
            Grid.SetRow(chartBorder, 0);
            body.Children.Add(chartBorder);

            _grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, CanUserDeleteRows = false,
                CanUserSortColumns = true, RowHeight = 31, FontSize = 11, Background = Brush("#111D26"), Foreground = Brush("#EAF0F2"),
                BorderBrush = Brush("#34434E"), GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HeadersVisibility = DataGridHeadersVisibility.Column, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
            AddColumn("محصول / دوره", "Label", 180);
            AddColumn("فاکتور", "InvoiceCount", 70, "N0");
            AddColumn("خروجی", "TicketCount", 70, "N0");
            AddColumn("وزن تخصیصی kg", "AllocatedWeightKg", 110, "N2");
            AddColumn("وزن قابل فروش kg", "SaleableWeightKg", 115, "N2");
            AddColumn("افت کل kg", "TotalLossKg", 95, "N2");
            AddColumn("افت %", "LossPercent", 80, "N2");
            AddColumn("فروش ناخالص ریال", "GrossSalesRial", 130, "N0");
            AddColumn("میانگین فی ریال/kg", "AverageSaleRateRialPerKg", 140, "N0");
            AddColumn("کمیسیون تخصیصی", "CommissionRial", 115, "N0");
            AddColumn("کرایه تخصیصی", "FreightRial", 110, "N0");
            AddColumn("کرایه ریال/kg", "FreightRialPerKg", 110, "N0");
            AddColumn("سایر کسورات", "OtherDeductionsRial", 110, "N0");
            AddColumn("صافی تخصیصی", "SystemNetRial", 120, "N0");
            Grid.SetRow(_grid, 1);
            body.Children.Add(_grid);
            root.Children.Add(body);
            Content = root;

            try
            {
                _productBox.ItemsSource = ProductPerformanceService.GetProductOptions();
                _sellerBox.ItemsSource = ProductPerformanceService.GetSellerOptions();
                _productBox.SelectedValue = 0;
                _sellerBox.SelectedValue = 0;
                SelectDefaultRange();
                RefreshGradeOptions();
                RefreshTicketOptions();
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show("بارگذاری گزینه‌های تحلیل ناموفق بود. ابتدا باید ساختار فاکتور فروش فعال باشد.\n\n" + ex.Message,
                    "تحلیل محصولات", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private ComboBox CreateCombo(double width)
        {
            return new ComboBox { Width = width, Height = 30, Margin = new Thickness(4, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        }

        private void AddPreset(string label, string key)
        {
            _rangePreset.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        }

        private static void AddChoice(ComboBox box, string label, string key)
        {
            box.Items.Add(new ComboBoxItem { Content = label, Tag = key });
        }

        private static void AddFilter(Panel host, string label, FrameworkElement control)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 6), VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(new TextBlock { Text = label, Foreground = Brush("#91A1AB"), FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            panel.Children.Add(control);
            host.Children.Add(panel);
        }

        private void AddColumn(string header, string path, double width, string format = null)
        {
            var binding = new System.Windows.Data.Binding(path);
            if (!string.IsNullOrEmpty(format)) binding.StringFormat = format;
            _grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = binding, Width = new DataGridLength(width) });
        }

        private void SelectDefaultRange()
        {
            string key = DashboardDateRangeResolver.Last7Days;
            try { key = DashboardDateRangeResolver.NormalizePreset(DashboardProfileService.Load().DefaultDateRangePreset); }
            catch { }
            foreach (ComboBoxItem item in _rangePreset.Items)
                if (string.Equals(Convert.ToString(item.Tag), key, StringComparison.OrdinalIgnoreCase))
                {
                    _rangePreset.SelectedItem = item;
                    break;
                }
            if (_rangePreset.SelectedItem == null) _rangePreset.SelectedIndex = 2;
            ApplyPresetToDates();
        }

        private void ApplyPresetToDates()
        {
            string key = SelectedPreset();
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
            }
            catch (Exception ex)
            {
                _updatingDates = false;
                MessageBox.Show(ex.Message, "بازه تحلیل", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private string SelectedPreset()
        {
            var item = _rangePreset.SelectedItem as ComboBoxItem;
            return item == null ? DashboardDateRangeResolver.Last7Days : Convert.ToString(item.Tag);
        }

        private void RangePreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_rangePreset == null || _fromDate == null || _toDate == null) return;
            ApplyPresetToDates();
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

        private void ProductBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_gradeBox == null) return;
            RefreshGradeOptions();
        }

        private void SellerBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_ticketBox == null || _fromDate == null || _toDate == null) return;
            RefreshTicketOptions();
        }

        private int SelectedInt(ComboBox box)
        {
            return box.SelectedValue == null ? 0 : Convert.ToInt32(box.SelectedValue, CultureInfo.InvariantCulture);
        }

        private string SelectedTag(ComboBox box)
        {
            var item = box.SelectedItem as ComboBoxItem;
            return item == null ? "" : Convert.ToString(item.Tag);
        }

        private void RefreshGradeOptions()
        {
            int productId = SelectedInt(_productBox);
            _gradeBox.ItemsSource = ProductPerformanceService.GetGradeOptions(productId);
            _gradeBox.SelectedValue = "";
        }

        private void RefreshTicketOptions()
        {
            if (!_fromDate.SelectedDate.HasValue || !_toDate.SelectedDate.HasValue) return;
            int previous = SelectedInt(_ticketBox);
            var options = ProductPerformanceService.GetSourceTicketOptions(
                _fromDate.SelectedDate.Value, _toDate.SelectedDate.Value, SelectedInt(_sellerBox));
            _ticketBox.ItemsSource = options;
            _ticketBox.SelectedValue = options.Any(x => x.Id == previous) ? previous : 0;
        }

        private void LoadData()
        {
            if (!_fromDate.SelectedDate.HasValue || !_toDate.SelectedDate.HasValue)
            {
                MessageBox.Show("تاریخ شروع و پایان را مشخص کنید.", "تحلیل محصولات", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var settings = DashboardProfileService.Load();
                DateTime periodStart;
                DateTime? configuredStart = DateTime.TryParseExact(settings.PeriodStartDateIso ?? "", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out periodStart) ? (DateTime?)periodStart : null;
                var range = DashboardDateRangeResolver.Resolve(SelectedPreset(), DateTime.Today, configuredStart,
                    _fromDate.SelectedDate, _toDate.SelectedDate);

                int productId = SelectedInt(_productBox);
                int sellerId = SelectedInt(_sellerBox);
                RefreshTicketOptions();
                int ticketId = SelectedInt(_ticketBox);
                string grade = _gradeBox.SelectedValue == null ? "" : Convert.ToString(_gradeBox.SelectedValue);
                string grouping = SelectedTag(_groupingBox);
                IList<ProductPerformanceRow> rows;
                bool trend = productId > 0;
                if (trend)
                    rows = ProductPerformanceService.GetProductTrend(range.FromDate, range.ToDate, productId, sellerId, ticketId, grade, grouping);
                else
                    rows = ProductPerformanceService.GetProductBreakdown(range.FromDate, range.ToDate, productId, sellerId, ticketId, grade);

                _grid.ItemsSource = rows;
                RenderChart(rows, SelectedTag(_metricBox), SelectedTag(_chartBox));
                _summary.Text = "بازه: " + range.DisplayLabel
                    + "  •  " + (trend ? "روند زمانی محصول انتخابی" : "رتبه‌بندی همه محصولات و درجات")
                    + "  •  " + rows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ردیف"
                    + "  •  فقط فاکتورهای APPROVED";
            }
            catch (Exception ex)
            {
                MessageBox.Show("محاسبه تحلیل محصولات ناموفق بود:\n" + ex.Message,
                    "تحلیل محصولات", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RenderChart(IList<ProductPerformanceRow> rows, string metric, string chartType)
        {
            var points = chartType == "BAR" ? rows.Take(24).ToList() : rows.ToList();
            if (points.Count == 0)
            {
                _chartHost.Content = new TextBlock { Text = "برای فیلترهای انتخاب‌شده داده فروش تأییدشده‌ای وجود ندارد.",
                    Foreground = Brush("#A7B5BE"), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center };
                return;
            }

            Func<ProductPerformanceRow, decimal> value = x => MetricValue(x, metric);
            decimal maximum = points.Max(value);
            if (maximum <= 0m)
            {
                _chartHost.Content = new TextBlock { Text = "مقدار شاخص انتخاب‌شده در این بازه صفر است.",
                    Foreground = Brush("#A7B5BE"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center };
                return;
            }

            if (chartType == "BAR")
            {
                var stack = new StackPanel();
                foreach (var row in points.OrderByDescending(value))
                {
                    var item = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                    item.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
                    item.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    item.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
                    var label = new TextBlock { Text = row.Label, Foreground = Brush("#D8E1E5"), FontSize = 10,
                        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                    Grid.SetColumn(label, 0); item.Children.Add(label);
                    var track = new Grid { Height = 18, Background = Brush("#1D2B35"), VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(8, 0, 8, 0) };
                    track.Children.Add(new Border { Width = Math.Max(2, 600 * (double)(value(row) / maximum)),
                        HorizontalAlignment = HorizontalAlignment.Left, Background = Brush("#238B65"), CornerRadius = new CornerRadius(4) });
                    Grid.SetColumn(track, 1); item.Children.Add(track);
                    var amount = new TextBlock { Text = FormatMetric(value(row), metric), Foreground = Brush("#B9D98B"),
                        FontSize = 10, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
                    Grid.SetColumn(amount, 2); item.Children.Add(amount);
                    stack.Children.Add(item);
                }
                _chartHost.Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                return;
            }

            const double width = 1120, height = 270, left = 50, right = 28, top = 24, bottom = 48;
            var canvas = new Canvas { Width = width, Height = height, ClipToBounds = true, Background = Brush("#111D26") };
            for (int i = 0; i < 4; i++)
            {
                double y = top + i * ((height - top - bottom) / 3);
                canvas.Children.Add(new Line { X1 = left, X2 = width - right, Y1 = y, Y2 = y, Stroke = Brush("#34434E"), StrokeThickness = 1 });
            }

            if (chartType == "COLUMN")
            {
                double slot = (width - left - right) / points.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    double barHeight = (double)(value(points[i]) / maximum) * (height - top - bottom);
                    double x = left + i * slot + slot * 0.22;
                    var rect = new Rectangle { Width = Math.Max(4, slot * 0.56), Height = Math.Max(2, barHeight),
                        Fill = Brush("#238B65"), RadiusX = 4, RadiusY = 4 };
                    Canvas.SetLeft(rect, x); Canvas.SetTop(rect, height - bottom - barHeight); canvas.Children.Add(rect);
                    AddChartLabel(canvas, FormatMetric(value(points[i]), metric), x - 12, Math.Max(1, height - bottom - barHeight - 18), 85);
                    AddChartLabel(canvas, ShortLabel(points[i].Label), x - 14, height - bottom + 7, Math.Max(52, slot));
                }
            }
            else
            {
                var line = new Polyline { Stroke = Brush("#56C69A"), StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round };
                double step = (width - left - right) / Math.Max(1, points.Count - 1);
                for (int i = 0; i < points.Count; i++)
                {
                    double x = left + i * step;
                    double y = height - bottom - (double)(value(points[i]) / maximum) * (height - top - bottom);
                    line.Points.Add(new Point(x, y));
                    var marker = new Ellipse { Width = 8, Height = 8, Fill = Brush("#EAF0F2"), Stroke = Brush("#238B65"), StrokeThickness = 2 };
                    Canvas.SetLeft(marker, x - 4); Canvas.SetTop(marker, y - 4); canvas.Children.Add(marker);
                    if (i % Math.Max(1, points.Count / 12) == 0)
                    {
                        AddChartLabel(canvas, FormatMetric(value(points[i]), metric), x - 24, Math.Max(0, y - 22), 90);
                        AddChartLabel(canvas, ShortLabel(points[i].Label), x - 26, height - bottom + 7, 90);
                    }
                }
                canvas.Children.Add(line);
            }
            _chartHost.Content = new ScrollViewer { Content = canvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        }

        private static void AddChartLabel(Canvas canvas, string text, double x, double y, double width)
        {
            var label = new TextBlock { Text = text, Width = width, TextAlignment = TextAlignment.Center, FontSize = 9,
                Foreground = Brush("#A7B5BE"), TextTrimming = TextTrimming.CharacterEllipsis };
            Canvas.SetLeft(label, x); Canvas.SetTop(label, y); canvas.Children.Add(label);
        }

        private static string ShortLabel(string label)
        {
            return string.IsNullOrWhiteSpace(label) ? "" : (label.Length > 12 ? label.Substring(0, 12) : label);
        }

        private static decimal MetricValue(ProductPerformanceRow row, string metric)
        {
            switch (metric)
            {
                case "GROSS_SALES": return row.GrossSalesRial;
                case "SALEABLE_WEIGHT": return row.SaleableWeightKg;
                case "TOTAL_LOSS": return row.TotalLossKg;
                case "LOSS_PERCENT": return row.LossPercent;
                case "COMMISSION": return row.CommissionRial;
                case "FREIGHT": return row.FreightRial;
                case "FREIGHT_PER_KG": return row.FreightRialPerKg;
                case "SYSTEM_NET": return row.SystemNetRial;
                default: return row.AverageSaleRateRialPerKg;
            }
        }

        private static string FormatMetric(decimal value, string metric)
        {
            string number = value.ToString(metric == "SALEABLE_WEIGHT" || metric == "TOTAL_LOSS" || metric == "LOSS_PERCENT" ? "N2" : "N0",
                CultureInfo.GetCultureInfo("fa-IR"));
            if (metric == "LOSS_PERCENT") return number + "٪";
            if (metric == "SALEABLE_WEIGHT" || metric == "TOTAL_LOSS") return number + " kg";
            if (metric == "AVERAGE_PRICE" || metric == "FREIGHT_PER_KG") return number + " ریال/kg";
            return number + " ریال";
        }

        private static Brush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
    }
}