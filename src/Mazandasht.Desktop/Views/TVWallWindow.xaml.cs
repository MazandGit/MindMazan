using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Mazandasht.Desktop.Services;
using Mazandasht.Desktop.Models;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Views
{
    public partial class TVWallWindow : Window
    {
        private readonly DispatcherTimer _rotationTimer;
        private DashboardProfileSettings _settings;
        private int _pageIndex;
        private bool _paused;
        private bool _refreshingMarket;
        private string _privacyProfile = "PUBLIC";
        private DashboardDateRange _activeDateRange;

        private static readonly Dictionary<string, string> PageNames = new Dictionary<string, string>
        {
            { "ops", "عملیات زنده و باسکول" },
            { "sorting", "سورتینگ و راندمان" },
            { "partner", "فروش و عملکرد همکاران" },
            { "finance", "نبض مالی و نقدینگی" },
            { "inventory", "انبار و گردش سبد" },
            { "cheques", "چک‌ها و سررسیدها" },
            { "workforce", "کارکنان و دستمزد" },
            { "rice", "گردش شالی و تبدیل برنج" },
            { "market", "بازار و نرخ‌های بیرونی" }
        };

        public TVWallWindow()
        {
            InitializeComponent();
            DesignerButton.Visibility = DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator) ? Visibility.Visible : Visibility.Collapsed;
            _settings = DashboardProfileService.Load();
            if (_settings.EnabledPages == null || _settings.EnabledPages.Count == 0)
                _settings.EnabledPages = DashboardProfileSettings.Defaults().EnabledPages;

            _rotationTimer = new DispatcherTimer();
            _rotationTimer.Interval = TimeSpan.FromSeconds(_settings.RotationSeconds);
            _rotationTimer.Tick += RotationTimer_Tick;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _privacyProfile = "PUBLIC";
            InitializeDateRangeControls();
            ApplyDateRangeSelection(false);
            UpdatePrivacyButton();
            RenderCurrentPage();
            UpdateClock();
            PauseButton.IsEnabled = _settings.AutoRotate;
            if (_settings.AutoRotate) _rotationTimer.Start();
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
            if (_settings.EnabledPages.Contains("market")) RefreshMarketDataAsync();
        }

        private void RotationTimer_Tick(object sender, EventArgs e)
        {
            UpdateClock();
            if (!_paused) MovePage(1);
            if (_settings.EnabledPages.Contains("market")) RefreshMarketDataAsync();
        }

        private void InitializeDateRangeControls()
        {
            string preset = DashboardDateRangeResolver.NormalizePreset(_settings.DefaultDateRangePreset);
            foreach (ComboBoxItem item in DateRangePresetBox.Items)
                if (string.Equals(Convert.ToString(item.Tag), preset, StringComparison.OrdinalIgnoreCase))
                {
                    DateRangePresetBox.SelectedItem = item;
                    break;
                }
            if (DateRangePresetBox.SelectedItem == null) DateRangePresetBox.SelectedIndex = 2;
            CustomFromDateBox.SelectedDate = DateTime.Today.AddDays(-6);
            CustomToDateBox.SelectedDate = DateTime.Today;
            UpdateCustomDateVisibility();
        }

        private void DateRangePresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CustomFromDateBox == null || CustomToDateBox == null) return;
            UpdateCustomDateVisibility();
        }

        private void UpdateCustomDateVisibility()
        {
            var item = DateRangePresetBox.SelectedItem as ComboBoxItem;
            bool custom = item != null && string.Equals(Convert.ToString(item.Tag), DashboardDateRangeResolver.Custom, StringComparison.OrdinalIgnoreCase);
            CustomFromDateBox.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            CustomToDateBox.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ApplyDateRange_Click(object sender, RoutedEventArgs e)
        {
            ApplyDateRangeSelection(true);
        }

        private void ApplyDateRangeSelection(bool refreshPage)
        {
            try
            {
                var item = DateRangePresetBox.SelectedItem as ComboBoxItem;
                string preset = item == null ? DashboardDateRangeResolver.Last7Days : Convert.ToString(item.Tag);
                DateTime periodStart;
                DateTime? configuredStart = DateTime.TryParseExact(_settings.PeriodStartDateIso ?? "", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out periodStart) ? (DateTime?)periodStart : null;
                _activeDateRange = DashboardDateRangeResolver.Resolve(preset, DateTime.Today, configuredStart,
                    CustomFromDateBox.SelectedDate, CustomToDateBox.SelectedDate);
                ActiveRangeText.Text = _activeDateRange.DisplayLabel;
                if (refreshPage) RenderCurrentPage();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "بازه زمانی داشبورد", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            var calendar = new PersianCalendar();
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            CurrentDateText.Text = string.Format(culture, "{0:0000}/{1:00}/{2:00}  •  {3:00}:{4:00}:{5:00}",
                calendar.GetYear(now), calendar.GetMonth(now), calendar.GetDayOfMonth(now),
                now.Hour, now.Minute, now.Second);
        }

        private void RenderCurrentPage()
        {
            if (_settings.EnabledPages.Count == 0)
            {
                PageTitle.Text = "صفحه‌ای انتخاب نشده است";
                PageHost.Content = BuildUnavailable("تنظیمات نمایش", "برای TV Wall حداقل یک صفحه در تنظیمات انتخاب کنید.");
                PageCounterText.Text = "۰ / ۰";
                return;
            }

            if (_pageIndex >= _settings.EnabledPages.Count) _pageIndex = 0;
            if (_pageIndex < 0) _pageIndex = _settings.EnabledPages.Count - 1;
            string page = _settings.EnabledPages[_pageIndex];
            PageTitle.Text = PageNames.ContainsKey(page) ? PageNames[page] : page;
            PageCounterText.Text = ( _pageIndex + 1).ToString("00", CultureInfo.InvariantCulture)
                + " / " + _settings.EnabledPages.Count.ToString("00", CultureInfo.InvariantCulture);
            StatusText.Text = "LOCAL SQLITE  •  READ ONLY  •  PROFILE: " + _privacyProfile
                + "  •  RANGE: " + (_activeDateRange == null ? "—" : _activeDateRange.DisplayLabel);

            try
            {
                string displayKey = DisplayTopologyService.GetDisplayKeyForWindow(this);
                var publishedLayout = WidgetLayoutService.LoadPublished(displayKey, page, _privacyProfile);
                if (publishedLayout != null && publishedLayout.Widgets != null && publishedLayout.Widgets.Count > 0)
                {
                    PageHost.Content = BuildPublishedLayout(publishedLayout);
                    StatusText.Text += "  •  LAYOUT V" + WidgetLayoutService.GetPublishedVersion(displayKey, page, _privacyProfile).ToString(CultureInfo.InvariantCulture);
                    return;
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "LAYOUT ERROR • built-in read-only view • " + ex.Message;
            }

            switch (page)
            {
                case "ops": PageHost.Content = BuildOperationsPage(); break;
                case "market": PageHost.Content = BuildMarketPage(); break;
                case "sorting": PageHost.Content = BuildUnavailable("سورتینگ و راندمان", "موتور Batch، خروجی گرید، ضایعات و تراز جرمی هنوز به دیتابیس عملیاتی متصل نشده است. هیچ عدد نمونه‌ای نمایش داده نمی‌شود."); break;
                case "partner": PageHost.Content = BuildPartnerPage(); break;
                case "finance": PageHost.Content = BuildUnavailable("نبض مالی و نقدینگی", "دفتر کل، بانک و تسویه هنوز Posting عملیاتی کامل ندارند. تا آن زمان مانده مالی یا سود و زیان تخمینی نمایش داده نمی‌شود."); break;
                case "inventory": PageHost.Content = BuildUnavailable("انبار و گردش سبد", "Ledger موجودی، انتقال انبار و گردش امانی سبد هنوز پیاده‌سازی نشده‌اند."); break;
                case "cheques": PageHost.Content = BuildUnavailable("چک‌ها و سررسیدها", "چرخه چک، رویدادهای وصول/برگشت و اتصال به بانک هنوز به موتور عملیاتی متصل نشده است."); break;
                case "workforce": PageHost.Content = BuildUnavailable("کارکنان و دستمزد", "محاسبه دستمزد فردی/گروهی و تسهیم هنوز Ledger قطعی ندارد."); break;
                case "rice": PageHost.Content = BuildUnavailable("گردش شالی و تبدیل برنج", "منبع RiseWeight ممیزی شده، اما Import تأیید نشده و موتور تبدیل شالی به برنج هنوز عملیاتی نیست."); break;
                default: PageHost.Content = BuildUnavailable("صفحه ناشناخته", "شناسه این صفحه در رجیستری فعلی وجود ندارد."); break;
            }
        }

        private UIElement BuildPublishedLayout(DashboardLayoutDocument layout)
        {
            var canvas = new Canvas
            {
                Width = layout.WidthPx,
                Height = layout.HeightPx,
                Background = Brush("#090E13"),
                ClipToBounds = true
            };
            var stats = Database.GetDashboardStats();
            foreach (var placement in layout.Widgets.Where(w => w.IsVisible).OrderBy(w => w.ZIndex))
            {
                FrameworkElement element = BuildPublishedWidget(placement, stats);
                if (element == null) continue;
                element.Width = placement.Width;
                element.Height = placement.Height;
                Canvas.SetLeft(element, placement.X);
                Canvas.SetTop(element, placement.Y);
                Canvas.SetZIndex(element, placement.ZIndex);
                canvas.Children.Add(element);
            }
            return new Viewbox { Stretch = Stretch.Uniform, Child = canvas, Margin = new Thickness(4) };
        }

        private FrameworkElement BuildPublishedWidget(DashboardWidgetPlacement placement, DashboardStats stats)
        {
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            switch (placement.Type)
            {
                case DashboardWidgetTypes.PendingDocuments:
                    return CreateKpiCard("اسناد منتظر بررسی", stats.PendingDocuments.ToString("N0", culture),
                        "سند • وضعیت REVIEW", "#D8B36C");
                case DashboardWidgetTypes.WeighTicketsToday:
                    return CreateKpiCard("قبض باسکول امروز", stats.TodayWeighTickets.ToString("N0", culture),
                        "قبض ثبت‌شده در تاریخ امروز", "#83CFA6");
                case DashboardWidgetTypes.NetWeightToday:
                    return CreateKpiCard("وزن خالص ثبت‌شده امروز", stats.TodayNetKg.ToString("N2", culture),
                        "کیلوگرم • شامل اسناد REVIEW", "#E2A46B");
                case DashboardWidgetTypes.ActiveParties:
                    return CreateKpiCard("طرف‌حساب‌های فعال", stats.ActiveParties.ToString("N0", culture),
                        "اطلاعات پایه محلی", "#9CB8D4");
                case DashboardWidgetTypes.WeighTrendSevenDays:
                case DashboardWidgetTypes.WeighTrendColumnSevenDays:
                    return DashboardWidgetRenderer.BuildColumnChart(_activeDateRange);
                case DashboardWidgetTypes.WeighTrendLineSevenDays:
                    return DashboardWidgetRenderer.BuildLineChart(_activeDateRange);
                case DashboardWidgetTypes.DocumentStatusDonut:
                    return DashboardWidgetRenderer.BuildDocumentStatusDonut();
                case DashboardWidgetTypes.RecentWeighTicketsTable:
                    return DashboardWidgetRenderer.BuildRecentWeighTicketsTable();
                case DashboardWidgetTypes.MarketQuotes:
                    return BuildMarketPage() as FrameworkElement;
                default:
                    return null;
            }
        }

        private void Designer_Click(object sender, RoutedEventArgs e)
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
            {
                MessageBox.Show("فقط مدیر مجاز به ویرایش چیدمان است.", "کنترل دسترسی",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool restartRotation = _rotationTimer.IsEnabled;
            _rotationTimer.Stop();
            try
            {
                var designer = new WidgetDesignerWindow { Owner = this };
                designer.ShowDialog();
                RenderCurrentPage();
            }
            finally
            {
                if (restartRotation && _settings.AutoRotate && !_paused) _rotationTimer.Start();
            }
        }

        private UIElement BuildOperationsPage()
        {
            var stats = Database.GetDashboardStats();
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var heading = new StackPanel { Margin = new Thickness(4, 8, 4, 16) };
            heading.Children.Add(new TextBlock { Text = "نمای لحظه‌ای از داده‌های ثبت‌شده در پایگاه داده محلی", FontSize = 17, Foreground = Brush("#A7B5BE") });
            heading.Children.Add(new TextBlock { Text = "وزن ثبت‌شده شامل اسناد در وضعیت بررسی نیز می‌شود و معادل موجودی قطعی یا وزن تأییدشده نیست.", FontSize = 11, Foreground = Brush("#758691"), Margin = new Thickness(0, 7, 0, 0) });
            Grid.SetRow(heading, 0);
            root.Children.Add(heading);

            var grid = new UniformGrid { Columns = 4, Rows = 1, VerticalAlignment = VerticalAlignment.Top };
            grid.Children.Add(CreateKpiCard("اسناد منتظر بررسی", stats.PendingDocuments.ToString("N0", culture), "سند • وضعیت REVIEW", "#D8B36C"));
            grid.Children.Add(CreateKpiCard("قبض باسکول امروز", stats.TodayWeighTickets.ToString("N0", culture), "قبض ثبت‌شده در تاریخ امروز", "#83CFA6"));
            grid.Children.Add(CreateKpiCard("وزن خالص ثبت‌شده امروز", stats.TodayNetKg.ToString("N2", culture), "کیلوگرم • شامل اسناد REVIEW", "#E2A46B"));
            grid.Children.Add(CreateKpiCard("طرف‌حساب‌های فعال", stats.ActiveParties.ToString("N0", culture), "اطلاعات پایه محلی", "#9CB8D4"));
            Grid.SetRow(grid, 1);
            root.Children.Add(grid);

            var trendChart = BuildWeighTrendChart(_activeDateRange);
            Grid.SetRow(trendChart, 2);
            root.Children.Add(trendChart);

            if (_privacyProfile == "MANAGEMENT")
            {
                var panel = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
                panel.Children.Add(new TextBlock { Text = "جزئیات محرمانه صف بررسی", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2"), Margin = new Thickness(0, 0, 0, 8) });
                var rows = DocumentService.GetPending().Take(6).ToList();
                if (rows.Count == 0)
                    panel.Children.Add(new TextBlock { Text = "در حال حاضر سندی در صف بررسی وجود ندارد.", Foreground = Brush("#A7B5BE"), FontSize = 12 });
                else
                {
                    var list = new DataGrid { ItemsSource = rows, AutoGenerateColumns = false, IsReadOnly = true, Height = 150, Background = Brush("#121B22"), Foreground = Brush("#EAF0F2"), BorderBrush = Brush("#34434E"), RowHeight = 26 };
                    list.Columns.Add(new DataGridTextColumn { Header = "شماره سند", Binding = new System.Windows.Data.Binding("DocumentNo"), Width = 180 });
                    list.Columns.Add(new DataGridTextColumn { Header = "نوع", Binding = new System.Windows.Data.Binding("DocumentType"), Width = 120 });
                    list.Columns.Add(new DataGridTextColumn { Header = "طرف حساب", Binding = new System.Windows.Data.Binding("PartyName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
                    panel.Children.Add(list);
                }
                Grid.SetRow(panel, 3);
                root.Children.Add(panel);
            }
            else
            {
                var note = new Border { Background = Brush("#111A22"), BorderBrush = Brush("#34434E"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(0, 12, 0, 0) };
                note.Child = new TextBlock { Text = "پروفایل عمومی فعال است؛ اطلاعات اشخاص و جزئیات اسناد در این نمایشگر پنهان شده‌اند.", FontSize = 12, Foreground = Brush("#A7B5BE") };
                Grid.SetRow(note, 3);
                root.Children.Add(note);
            }
            return root;
        }

        private UIElement BuildWeighTrendChart(DashboardDateRange range)
        {
            var points = DashboardQueryService.GetWeighSummary(range);
            decimal maximum = points.Count == 0 ? 0m : points.Max(p => p.NetKg);
            decimal total = points.Sum(p => p.NetKg);
            int tickets = points.Sum(p => p.TicketCount);
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            var panel = new Border
            {
                Background = Brush("#CC111A22"),
                BorderBrush = Brush("#664D606D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 16, 0, 0),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 2, Opacity = 0.18 }
            };
            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var title = new StackPanel();
            title.Children.Add(new TextBlock { Text = "روند وزن خالص ثبت‌شده • " + range.DisplayLabel, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2") });
            title.Children.Add(new TextBlock { Text = "جمع دوره: " + total.ToString("N2", culture) + " کیلوگرم  •  تعداد قبض: " + tickets.ToString("N0", culture), FontSize = 10, Foreground = Brush("#91A1AB"), Margin = new Thickness(0, 5, 0, 0) });
            Grid.SetRow(title, 0);
            content.Children.Add(title);

            var columns = new UniformGrid { Columns = Math.Max(1, points.Count), Margin = new Thickness(4, 10, 4, 4) };
            var calendar = new PersianCalendar();
            foreach (var point in points)
            {
                var column = new Grid { Margin = new Thickness(4, 0, 4, 0), MinWidth = 48 };
                column.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                column.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                column.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var value = new TextBlock
                {
                    Text = point.NetKg.ToString("N0", culture),
                    FontSize = 10,
                    Foreground = Brush("#B9D98B"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 5)
                };
                Grid.SetRow(value, 0);
                column.Children.Add(value);

                var barArea = new Grid { Height = 104, VerticalAlignment = VerticalAlignment.Bottom };
                double barHeight = maximum <= 0m ? 0d : Math.Max(3d, (double)(point.NetKg / maximum) * 94d);
                if (barHeight > 0)
                {
                    var bar = new Border
                    {
                        Width = 26,
                        Height = barHeight,
                        Background = Brush("#238B65"),
                        CornerRadius = new CornerRadius(6, 6, 2, 2),
                        VerticalAlignment = VerticalAlignment.Bottom,
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    barArea.Children.Add(bar);
                }
                else
                {
                    barArea.Children.Add(new Border { Height = 1, Background = Brush("#34434E"), VerticalAlignment = VerticalAlignment.Bottom });
                }
                Grid.SetRow(barArea, 1);
                column.Children.Add(barArea);

                string dateLabel = range.SuggestedGrouping == "MONTH"
                    ? calendar.GetMonth(point.LocalDate).ToString("00", culture) + "/" + calendar.GetYear(point.LocalDate).ToString("0000", culture)
                    : calendar.GetDayOfMonth(point.LocalDate).ToString("00", culture) + "/" + calendar.GetMonth(point.LocalDate).ToString("00", culture);
                var date = new TextBlock { Text = dateLabel, FontSize = 10, Foreground = Brush("#A7B5BE"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
                Grid.SetRow(date, 2);
                column.Children.Add(date);
                columns.Children.Add(column);
            }
            Grid.SetRow(columns, 1);
            content.Children.Add(columns);

            var foot = new TextBlock
            {
                Text = maximum <= 0m
                    ? "در این بازه قبض باسکول دارای وزن ثبت‌شده وجود ندارد."
                    : "مبنای نمودار: قبض‌های ثبت‌شده در دفتر باسکول، شامل اسناد REVIEW؛ نه موجودی قطعی انبار.",
                FontSize = 10,
                Foreground = Brush("#758691"),
                Margin = new Thickness(0, 6, 0, 0)
            };
            Grid.SetRow(foot, 2);
            content.Children.Add(foot);
            panel.Child = content;
            return panel;
        }

        private UIElement BuildPartnerPage()
        {
            IList<SellerPerformanceRow> rows;
            try
            {
                if (!InvoiceSchemaService.IsCurrent)
                    return BuildUnavailable("فروش و عملکرد همکاران", "ساختار فاکتور هنوز با تأیید مدیر نصب نشده است.");
                rows = SellerPerformanceService.GetPerformance(_activeDateRange.FromDate, _activeDateRange.ToDate);
            }
            catch (Exception ex)
            {
                return BuildUnavailable("فروش و عملکرد همکاران", "گزارش از داده‌های فاکتورهای تأییدشده خوانده می‌شود؛ منبع فعلاً در دسترس نیست: " + ex.Message);
            }

            var culture = CultureInfo.GetCultureInfo("fa-IR");
            if (rows.Count == 0)
                return BuildUnavailable("فروش و عملکرد همکاران", "در بازه " + _activeDateRange.DisplayLabel + " فاکتور فروش تأییدشده‌ای وجود ندارد.");

            long gross = rows.Sum(x => x.GrossSalesRial);
            long commission = rows.Sum(x => x.CommissionRial);
            long freight = rows.Sum(x => x.FreightRial);
            long net = rows.Sum(x => x.SystemNetRial);
            long variance = rows.Sum(x => x.AbsoluteVarianceRial);
            long open = rows.Sum(x => x.OpenBalanceRial);
            decimal weight = rows.Sum(x => x.SaleableWeightKg);
            int invoices = rows.Sum(x => x.InvoiceCount);

            var root = new Grid { Margin = new Thickness(4, 8, 4, 8) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var heading = new StackPanel { Margin = new Thickness(4, 0, 4, 14) };
            heading.Children.Add(new TextBlock { Text = "تحلیل فروش بارفروشان • " + _activeDateRange.DisplayLabel, FontSize = 18, Foreground = Brush("#EAF0F2"), FontWeight = FontWeights.SemiBold });
            heading.Children.Add(new TextBlock { Text = "فقط فاکتورهای تأییدشده؛ مبالغ از فاکتور و مانده از تخصیص رسیدهای تأییدشده استخراج می‌شود.", FontSize = 11, Foreground = Brush("#91A1AB"), Margin = new Thickness(0, 5, 0, 0) });
            Grid.SetRow(heading, 0); root.Children.Add(heading);

            var cards = new UniformGrid { Columns = 4, Rows = 2, Margin = new Thickness(0, 0, 0, 12) };
            cards.Children.Add(CreateKpiCard("فروش ناخالص", gross.ToString("N0", culture), "ریال • " + invoices.ToString("N0", culture) + " فاکتور", "#83CFA6"));
            cards.Children.Add(CreateKpiCard("وزن قابل فروش", weight.ToString("N2", culture), "کیلوگرم", "#9CB8D4"));
            cards.Children.Add(CreateKpiCard("کمیسیون ثبت‌شده", commission.ToString("N0", culture), "ریال • کسرشده در محاسبه صافی", "#E6A34A"));
            cards.Children.Add(CreateKpiCard("کرایه ثبت‌شده", freight.ToString("N0", culture), "ریال • کسورات فاکتور", "#B58BD6"));
            cards.Children.Add(CreateKpiCard("صافی سیستمی", net.ToString("N0", culture), "ریال • قبل از پرداخت", "#83CFA6"));
            cards.Children.Add(CreateKpiCard("مغایرت قدرمطلق", variance.ToString("N0", culture), "ریال • مجموع قدرمطلق اختلاف‌ها", "#D47B7B"));
            cards.Children.Add(CreateKpiCard("مانده باز", open.ToString("N0", culture), "ریال • پس از رسیدهای مؤثر", "#E6A34A"));
            cards.Children.Add(CreateKpiCard("بارفروش دارای فروش", rows.Count.ToString("N0", culture), "طرف‌حساب در بازه", "#9CB8D4"));
            Grid.SetRow(cards, 1); root.Children.Add(cards);

            if (_privacyProfile == "MANAGEMENT")
            {
                var table = new DataGrid { ItemsSource = rows.OrderByDescending(x => x.GrossSalesRial).Take(12).ToList(),
                    AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, RowHeight = 30,
                    Background = Brush("#111A22"), Foreground = Brush("#EAF0F2"), BorderBrush = Brush("#34434E"),
                    GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HeadersVisibility = DataGridHeadersVisibility.Column };
                table.Columns.Add(new DataGridTextColumn { Header = "بارفروش", Binding = new System.Windows.Data.Binding("PartyName"), Width = 150 });
                table.Columns.Add(new DataGridTextColumn { Header = "فاکتور", Binding = new System.Windows.Data.Binding("InvoiceCount"), Width = 70 });
                table.Columns.Add(new DataGridTextColumn { Header = "وزن قابل فروش", Binding = new System.Windows.Data.Binding("SaleableWeightKg") { StringFormat = "N2" }, Width = 110 });
                table.Columns.Add(new DataGridTextColumn { Header = "فروش ناخالص", Binding = new System.Windows.Data.Binding("GrossSalesRial") { StringFormat = "N0" }, Width = 120 });
                table.Columns.Add(new DataGridTextColumn { Header = "کمیسیون", Binding = new System.Windows.Data.Binding("CommissionRial") { StringFormat = "N0" }, Width = 110 });
                table.Columns.Add(new DataGridTextColumn { Header = "کرایه", Binding = new System.Windows.Data.Binding("FreightRial") { StringFormat = "N0" }, Width = 100 });
                table.Columns.Add(new DataGridTextColumn { Header = "صافی", Binding = new System.Windows.Data.Binding("SystemNetRial") { StringFormat = "N0" }, Width = 120 });
                table.Columns.Add(new DataGridTextColumn { Header = "مغایرت", Binding = new System.Windows.Data.Binding("VarianceRial") { StringFormat = "N0" }, Width = 110 });
                table.Columns.Add(new DataGridTextColumn { Header = "هشدار", Binding = new System.Windows.Data.Binding("WarningCount"), Width = 70 });
                table.Columns.Add(new DataGridTextColumn { Header = "مانده", Binding = new System.Windows.Data.Binding("OpenBalanceRial") { StringFormat = "N0" }, Width = 120 });
                Grid.SetRow(table, 2); root.Children.Add(table);
            }
            else
            {
                var privacyNote = new Border { Background = Brush("#111A22"), BorderBrush = Brush("#34434E"),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18), Margin = new Thickness(0, 6, 0, 0) };
                privacyNote.Child = new TextBlock { Text = "نمایش عمومی: فقط شاخص‌های تجمیعی نمایش داده می‌شوند؛ نام اشخاص و جزئیات فاکتورها پنهان است.",
                    Foreground = Brush("#A7B5BE"), FontSize = 12 };
                Grid.SetRow(privacyNote, 2); root.Children.Add(privacyNote);
            }
            return root;
        }

        private UIElement BuildMarketPage()
        {
            var quotes = MarketDataService.GetCachedQuotes().Where(q =>
                (q.Provider == "NerkhAra" && _settings.EnableNerkhAra)
                || (q.Provider == "Tabloo" && _settings.EnableTabloo)
                || (q.Provider == "Frankfurter" && _settings.EnableFrankfurter)
                || (q.Provider == "Custom" && _settings.EnableCustom)).ToList();
            var root = new StackPanel { Margin = new Thickness(4, 10, 4, 10) };
            root.Children.Add(new TextBlock { Text = "داده‌های بیرونی صرفاً اطلاع‌رسانی هستند و در عملیات مالی یا قیمت‌گذاری داخلی دخالت ندارند.", FontSize = 13, Foreground = Brush("#A7B5BE"), Margin = new Thickness(0, 0, 0, 18) });
            if (quotes.Count == 0)
            {
                root.Children.Add(BuildUnavailable("داده بازار در دسترس نیست", "در اولین دریافت، اتصال اینترنت لازم است. پس از دریافت موفق، آخرین داده در دیتابیس محلی Cache می‌شود."));
                return root;
            }

            var grid = new UniformGrid { Columns = 3 };
            foreach (var quote in quotes.OrderBy(q => q.Provider).ThenBy(q => q.Symbol).Take(12))
            {
                string value = quote.Price.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
                string unit = string.IsNullOrWhiteSpace(quote.Unit) ? "واحد اعلام نشده" : quote.Unit;
                if (string.Equals(quote.Unit, "IRT", StringComparison.OrdinalIgnoreCase)) unit = "تومان (IRT)";
                else if (string.Equals(quote.Unit, "IRR", StringComparison.OrdinalIgnoreCase)) unit = "ریال (IRR)";
                string freshness = !quote.FreshnessKnown ? "تازگی مستقیم در پاسخ اعلام نشده"
                    : (quote.Stale ? "آخرین داده دریافتی • قدیمی" : "طبق پرچم منبع تازه");
                string sourceTime = string.IsNullOrWhiteSpace(quote.UpdatedAt) ? "زمان منبع اعلام نشده" : "زمان منبع: " + quote.UpdatedAt;
                string fetchedTime = string.IsNullOrWhiteSpace(quote.FetchedAtUtc) ? "زمان دریافت محلی نامشخص" : "دریافت UTC: " + quote.FetchedAtUtc;
                string source = string.IsNullOrWhiteSpace(quote.SourceUrl) ? quote.Provider : quote.Provider + " • " + quote.SourceUrl;
                var card = CreateKpiCard(quote.Name, value, unit + "  •  " + source + "  •  " + freshness + "  •  " + sourceTime + "  •  " + fetchedTime, quote.Stale ? "#D8B36C" : "#83CFA6");
                card.Margin = new Thickness(0, 0, 12, 12);
                grid.Children.Add(card);
            }
            root.Children.Add(grid);
            root.Children.Add(new TextBlock { Text = "منابع: NerkhAra، Tabloo و Frankfurter • زمان هر نرخ طبق داده ارائه‌دهنده نگهداری می‌شود.", FontSize = 10, Foreground = Brush("#758691"), Margin = new Thickness(0, 10, 0, 0) });
            return new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        }

        private UIElement BuildUnavailable(string title, string message)
        {
            var panel = new Border
            {
                Background = Brush("#111A22"),
                BorderBrush = Brush("#34434E"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(34),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 3, Opacity = 0.20 },
                Margin = new Thickness(4, 10, 4, 10)
            };
            var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2") });
            content.Children.Add(new TextBlock { Text = message, FontSize = 15, Foreground = Brush("#A7B5BE"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0), MaxWidth = 1050 });
            content.Children.Add(new TextBlock { Text = "وضعیت: منبع داده عملیاتی هنوز تأیید/متصل نشده است.", FontSize = 11, Foreground = Brush("#D8B36C"), Margin = new Thickness(0, 22, 0, 0) });
            panel.Child = content;
            return panel;
        }

        private Border CreateKpiCard(string title, string value, string caption, string accent)
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = title, FontSize = 13, Foreground = Brush("#A7B5BE"), TextWrapping = TextWrapping.Wrap });
            content.Children.Add(new TextBlock { Text = value, FontSize = 34, FontWeight = FontWeights.Bold, Foreground = Brush(accent), Margin = new Thickness(0, 14, 0, 8) });
            content.Children.Add(new TextBlock { Text = caption, FontSize = 10, Foreground = Brush("#758691"), TextWrapping = TextWrapping.Wrap });
            return new Border
            {
                Background = Brush("#CC141F27"),
                BorderBrush = Brush("#664D606D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(22),
                Margin = new Thickness(0, 0, 12, 0),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 2, Opacity = 0.22 },
                Child = content
            };
        }

        private static SolidColorBrush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        private async void RefreshMarketDataAsync()
        {
            if (_refreshingMarket) return;
            _refreshingMarket = true;
            try
            {
                await MarketDataService.RefreshAsync(_settings);
                if (_settings.EnabledPages.Count > 0 && _settings.EnabledPages[_pageIndex] == "market")
                    Dispatcher.Invoke(RenderCurrentPage);
            }
            catch { /* Market feeds are optional and must never interrupt the local application. */ }
            finally { _refreshingMarket = false; }
        }

        private void MovePage(int direction)
        {
            if (_settings.EnabledPages.Count == 0) return;
            _pageIndex = (_pageIndex + direction + _settings.EnabledPages.Count) % _settings.EnabledPages.Count;
            RenderCurrentPage();
        }

        private void PreviousPage_Click(object sender, RoutedEventArgs e) { MovePage(-1); }
        private void NextPage_Click(object sender, RoutedEventArgs e) { MovePage(1); }

        private void PauseRotation_Click(object sender, RoutedEventArgs e)
        {
            if (!_settings.AutoRotate) return;
            _paused = !_paused;
            PauseButton.Content = _paused ? "▶ ادامه" : "Ⅱ توقف";
        }

        private void TogglePrivacy_Click(object sender, RoutedEventArgs e)
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
            {
                MessageBox.Show("فعال‌سازی پروفایل محرمانه فقط برای مدیر مجاز است.", "کنترل دسترسی", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_privacyProfile == "PUBLIC")
            {
                if (MessageBox.Show("اطلاعات جزئی اسناد و اشخاص روی نمایشگر دوم قابل مشاهده خواهد شد. فقط در محیط کنترل‌شده ادامه دهید؟",
                    "فعال‌سازی پروفایل محرمانه", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                _privacyProfile = "MANAGEMENT";
            }
            else _privacyProfile = "PUBLIC";
            UpdatePrivacyButton();
            RenderCurrentPage();
        }

        private void UpdatePrivacyButton()
        {
            PrivacyButton.Content = _privacyProfile == "PUBLIC" ? "◉ عمومی" : "◈ محرمانه";
            PrivacyButton.Background = _privacyProfile == "PUBLIC" ? Brush("#1A2931") : Brush("#6B4C28");
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            if (!(Session.IsAdministrator || Session.Role == "MANAGER"))
            {
                MessageBox.Show("فقط مدیر مجاز به تغییر تنظیمات TV Wall است.");
                return;
            }
            var dialog = new TVWallSettingsWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                _settings = DashboardProfileService.Load();
                InitializeDateRangeControls();
                ApplyDateRangeSelection(false);
                _paused = false;
                PauseButton.IsEnabled = _settings.AutoRotate;
                _pageIndex = 0;
                _rotationTimer.Interval = TimeSpan.FromSeconds(_settings.RotationSeconds);
                if (_settings.AutoRotate && !_paused) _rotationTimer.Start();
                else _rotationTimer.Stop();
                RenderCurrentPage();
                if (_settings.EnabledPages.Contains("market")) RefreshMarketDataAsync();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Right) MovePage(-1);
            else if (e.Key == Key.Left) MovePage(1);
            else if (e.Key == Key.Space) PauseRotation_Click(this, new RoutedEventArgs());
        }

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                var secondary = DisplayTopologyService.GetSecondaryScreen();
                if (secondary != null)
                {
                    Topmost = true;
                    DisplayTopologyService.PlaceOnScreen(this, secondary);
                    StatusText.Text = "SECOND DISPLAY CONNECTED  •  READ ONLY";
                    RenderCurrentPage();
                }
                else
                {
                    Topmost = false;
                    WindowState = WindowState.Normal;
                    Width = 1280;
                    Height = 720;
                    var primary = DisplayTopologyService.GetPrimaryScreen();
                    if (primary != null)
                    {
                        var bounds = primary.WorkingArea;
                        Left = bounds.Left + Math.Max(0, (bounds.Width - Width) / 2);
                        Top = bounds.Top + Math.Max(0, (bounds.Height - Height) / 2);
                    }
                    StatusText.Text = "SECOND DISPLAY DISCONNECTED  •  PREVIEW MODE";
                    RenderCurrentPage();
                }
            }));
        }

        protected override void OnClosed(EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
            _rotationTimer.Stop();
            base.OnClosed(e);
        }
    }
}
