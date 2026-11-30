using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public sealed class WidgetCatalogItem
    {
        public string Type { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public int DefaultWidth { get; set; }
        public int DefaultHeight { get; set; }
    }

    public partial class WidgetDesignerWindow : Window
    {
        private const int MaximumUndoSteps = 50;
        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
        private readonly List<string> _undo = new List<string>();
        private readonly List<string> _redo = new List<string>();
        private DashboardLayoutDocument _layout;
        private DashboardWidgetPlacement _selected;
        private Border _dragElement;
        private bool _dragging;
        private bool _loading;
        private bool _dirty;
        private bool _syncingLayerSelection;
        private double _zoom = 0.45;
        private Point _dragStart;
        private int _dragStartX;
        private int _dragStartY;
        private int _resizeStartWidth;
        private int _resizeStartHeight;
        private DashboardWidgetPlacement _resizingWidget;
        private double _resizeAccumulatedX;
        private double _resizeAccumulatedY;

        private sealed class ChoiceItem
        {
            public string Key { get; set; }
            public string Title { get; set; }
        }

        private sealed class LayerItem
        {
            public DashboardWidgetPlacement Widget { get; set; }
            public string Title { get; set; }
            public string Meta { get; set; }
        }

        public WidgetDesignerWindow()
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("فقط توسعه‌دهنده یا مدیر مجاز به ورود به طراح چیدمان است.");

            InitializeComponent();
            DisplayBox.ItemsSource = new[]
            {
                new ChoiceItem { Key = "PRIMARY", Title = "نمایشگر اصلی" },
                new ChoiceItem { Key = "SECONDARY", Title = "نمایشگر دوم" }
            };
            DisplayBox.DisplayMemberPath = "Title";
            DisplayBox.SelectedValuePath = "Key";
            PageBox.ItemsSource = new[]
            {
                new ChoiceItem { Key = "ops", Title = "عملیات زنده" },
                new ChoiceItem { Key = "sorting", Title = "سورتینگ" },
                new ChoiceItem { Key = "partner", Title = "همکاران و فروش" },
                new ChoiceItem { Key = "finance", Title = "مالی" },
                new ChoiceItem { Key = "inventory", Title = "انبار و سبد" },
                new ChoiceItem { Key = "cheques", Title = "چک‌ها" },
                new ChoiceItem { Key = "workforce", Title = "کارکنان" },
                new ChoiceItem { Key = "rice", Title = "شالی و برنج" },
                new ChoiceItem { Key = "market", Title = "بازار بیرونی" }
            };
            PageBox.DisplayMemberPath = "Title";
            PageBox.SelectedValuePath = "Key";
            PrivacyBox.ItemsSource = new[]
            {
                new ChoiceItem { Key = "PUBLIC", Title = "عمومی" },
                new ChoiceItem { Key = "MANAGEMENT", Title = "محرمانه مدیریتی" }
            };
            PrivacyBox.DisplayMemberPath = "Title";
            PrivacyBox.SelectedValuePath = "Key";
            ZoomBox.ItemsSource = new[] { "25%", "35%", "45%", "55%", "65%", "75%", "90%" };
            ZoomBox.SelectedItem = "45%";
            PreviewResolutionBox.ItemsSource = new[]
            {
                new ChoiceItem { Key = "1920x1080", Title = "1920 × 1080" },
                new ChoiceItem { Key = "2560x1440", Title = "2560 × 1440" },
                new ChoiceItem { Key = "3840x2160", Title = "3840 × 2160" }
            };
            PreviewResolutionBox.DisplayMemberPath = "Title";
            PreviewResolutionBox.SelectedValuePath = "Key";
            PreviewResolutionBox.SelectedValue = "1920x1080";
            DisplayBox.SelectedValue = DisplayTopologyService.GetSecondaryScreen() == null ? "PRIMARY" : "SECONDARY";
            PageBox.SelectedValue = "ops";
            PrivacyBox.SelectedValue = "PUBLIC";
            RefreshTemplates();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadScreenResolution();
            RefreshCatalog();
            LoadTarget();
        }

        private void LoadScreenResolution()
        {
            string key = Convert.ToString(DisplayBox.SelectedValue, CultureInfo.InvariantCulture);
            if (key != "PRIMARY" && key != "SECONDARY") return;
            var screen = DisplayTopologyService.GetScreenByKey(key);
            if (screen == null)
            {
                WidthBox.Text = "1920";
                HeightBox.Text = "1080";
                StatusText.Text = "نمایشگر دوم متصل نیست؛ رزولوشن مرجع قابل ویرایش است.";
                return;
            }
            WidthBox.Text = screen.Bounds.Width.ToString(CultureInfo.InvariantCulture);
            HeightBox.Text = screen.Bounds.Height.ToString(CultureInfo.InvariantCulture);
        }

        private void LoadTarget()
        {
            string display = Convert.ToString(DisplayBox.SelectedValue, CultureInfo.InvariantCulture);
            string page = Convert.ToString(PageBox.SelectedValue, CultureInfo.InvariantCulture);
            string privacy = Convert.ToString(PrivacyBox.SelectedValue, CultureInfo.InvariantCulture);
            int width = ReadPositive(WidthBox.Text, 1920);
            int height = ReadPositive(HeightBox.Text, 1080);

            _loading = true;
            try
            {
                _layout = WidgetLayoutService.LoadDraft(display, page, privacy, width, height);
                WidthBox.Text = _layout.WidthPx.ToString(CultureInfo.InvariantCulture);
                HeightBox.Text = _layout.HeightPx.ToString(CultureInfo.InvariantCulture);
                GridXBox.Text = _layout.GridStepX.ToString(CultureInfo.InvariantCulture);
                GridYBox.Text = _layout.GridStepY.ToString(CultureInfo.InvariantCulture);
                SnapBox.IsChecked = _layout.SnapEnabled;
                PreventOverlapBox.IsChecked = _layout.PreventOverlap;
                _selected = null;
                ClearProperties();
                _undo.Clear();
                _redo.Clear();
                _dirty = false;
                RefreshCatalog();
                RefreshTemplates();
                RenderCanvas();
                int version = WidgetLayoutService.GetPublishedVersion(display, page, privacy);
                VersionText.Text = version == 0 ? "پیش‌نویس محلی • هنوز نسخه منتشرشده ندارد"
                    : "نسخه فعال " + version.ToString(CultureInfo.InvariantCulture) + " • پیش‌نویس قابل ویرایش";
                StatusText.Text = "چیدمان بارگذاری شد؛ " + _layout.Widgets.Count.ToString(CultureInfo.InvariantCulture) + " ویجت";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "بارگذاری چیدمان", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { _loading = false; }
        }

        private void LoadLayout_Click(object sender, RoutedEventArgs e)
        {
            if (_dirty)
            {
                var choice = MessageBox.Show("تغییرات ذخیره نشده‌اند. بله: ذخیره پیش‌نویس / خیر: دورریختن تغییرات / انصراف: ادامه ویرایش.",
                    "بارگذاری چیدمان دیگر", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes && !SaveDraft()) return;
            }
            LoadScreenResolution();
            LoadTarget();
        }

        private void PageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading && CatalogList != null)
            {
                RefreshCatalog();
                RefreshTemplates();
            }
        }

        private void PrivacyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading && CatalogList != null)
            {
                RefreshCatalog();
                RefreshTemplates();
            }
        }

        private void RefreshTemplates()
        {
            if (TemplateBox == null) return;
            string page = Convert.ToString(PageBox.SelectedValue, CultureInfo.InvariantCulture);
            string privacy = Convert.ToString(PrivacyBox.SelectedValue, CultureInfo.InvariantCulture);
            var templates = new List<ChoiceItem>();
            if (page == "ops")
            {
                templates.Add(new ChoiceItem { Key = "ops.operational", Title = "عملیاتی • نمودار ستونی" });
                templates.Add(new ChoiceItem { Key = "ops.tvwall", Title = "TV Wall • نمای خطی" });
                if (privacy == "MANAGEMENT")
                    templates.Add(new ChoiceItem { Key = "ops.management", Title = "مدیریتی • تحلیل و جدول" });
            }
            else if (page == "market")
                templates.Add(new ChoiceItem { Key = "market.tvwall", Title = "TV Wall • بازار" });

            TemplateBox.ItemsSource = templates;
            TemplateBox.SelectedIndex = templates.Count > 0 ? 0 : -1;
        }

        private void ApplyTemplate_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            string templateId = Convert.ToString(TemplateBox.SelectedValue, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(templateId))
            {
                MessageBox.Show("برای این صفحه و پروفایل قالب آماده‌ای وجود ندارد.");
                return;
            }
            if (MessageBox.Show("قالب انتخاب‌شده جایگزین ویجت‌های پیش‌نویس فعلی می‌شود. نسخه منتشرشده تغییر نمی‌کند. ادامه می‌دهید؟",
                "اعمال قالب آماده", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                PushUndo();
                _layout = DashboardLayoutTemplateFactory.Create(templateId, _layout);
                _selected = null;
                ClearProperties();
                UpdateMetaFields();
                RefreshCatalog();
                RenderCanvas();
                MarkDirty("قالب آماده اعمال شد؛ برای فعال‌سازی باید پیش‌نویس را ذخیره و منتشر کنید.");
            }
            catch (Exception ex)
            {
                if (_undo.Count > 0) _undo.RemoveAt(_undo.Count - 1);
                MessageBox.Show(ex.Message, "اعمال قالب", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RefreshCatalog()
        {
            string page = Convert.ToString(PageBox.SelectedValue, CultureInfo.InvariantCulture);
            var items = new List<WidgetCatalogItem>();
            if (page == "ops")
            {
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.PendingDocuments, Title = "اسناد در انتظار بررسی", Description = "تعداد اسناد دارای وضعیت REVIEW؛ فقط شمارش واقعی", DefaultWidth = 340, DefaultHeight = 160 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.WeighTicketsToday, Title = "قبض باسکول امروز", Description = "تعداد قبض‌های ثبت‌شده امروز از SQLite", DefaultWidth = 340, DefaultHeight = 160 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.NetWeightToday, Title = "وزن خالص امروز", Description = "جمع وزن خالص ثبت‌شده؛ شامل اسناد REVIEW", DefaultWidth = 340, DefaultHeight = 160 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.ActiveParties, Title = "طرف‌حساب‌های فعال", Description = "تعداد طرف‌حساب‌های فعال در اطلاعات پایه", DefaultWidth = 340, DefaultHeight = 160 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.WeighTrendSevenDays, Title = "نمودار ستونی وزن هفت‌روزه (قدیمی)", Description = "نمای سازگار با Layoutهای نسخه قبل؛ منبع واقعی باسکول", DefaultWidth = 900, DefaultHeight = 480 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.WeighTrendLineSevenDays, Title = "نمودار خطی وزن", Description = "روند روزانه وزن خالص ثبت‌شده در ۷ روز اخیر", DefaultWidth = 900, DefaultHeight = 360 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.WeighTrendColumnSevenDays, Title = "نمودار ستونی وزن", Description = "مقایسه وزن خالص روزانه در ۷ روز اخیر", DefaultWidth = 900, DefaultHeight = 360 });
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.DocumentStatusDonut, Title = "نمودار حلقوی وضعیت اسناد", Description = "توزیع واقعی وضعیت اسناد بدون نمایش اطلاعات اشخاص", DefaultWidth = 620, DefaultHeight = 360 });
                if (string.Equals(Convert.ToString(PrivacyBox.SelectedValue, CultureInfo.InvariantCulture), "MANAGEMENT", StringComparison.OrdinalIgnoreCase))
                    items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.RecentWeighTicketsTable, Title = "جدول تحلیلی قبض‌های اخیر", Description = "جدول فقط‌خواندنی شامل مشخصات طرف حساب؛ فقط پروفایل مدیریتی", DefaultWidth = 1200, DefaultHeight = 460 });
            }
            else if (page == "market")
            {
                items.Add(new WidgetCatalogItem { Type = DashboardWidgetTypes.MarketQuotes, Title = "نرخ‌های بازار بیرونی", Description = "آخرین داده‌های Cache شده از Providerهای فعال؛ صرفاً اطلاعاتی", DefaultWidth = 1000, DefaultHeight = 600 });
            }

            CatalogList.ItemsSource = items;
            CatalogHintText.Text = items.Count == 0
                ? "برای این صفحه هنوز منبع داده عملیاتی متصل نشده است؛ ویجت قابل افزودن نیست."
                : "KPI، نمودارها و جدول فقط از Queryهای واقعی SQLite تغذیه می‌شوند؛ جدول جزئیات فقط برای MANAGEMENT است.";
        }

        private bool EnsureTargetMatchesLayout()
        {
            if (_layout == null) return false;
            bool matches = string.Equals(Convert.ToString(DisplayBox.SelectedValue, CultureInfo.InvariantCulture), _layout.DisplayKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Convert.ToString(PageBox.SelectedValue, CultureInfo.InvariantCulture), _layout.PageId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Convert.ToString(PrivacyBox.SelectedValue, CultureInfo.InvariantCulture), _layout.PrivacyProfile, StringComparison.OrdinalIgnoreCase);
            if (!matches)
                MessageBox.Show("هدف طراحی تغییر کرده است. ابتدا «بارگذاری» را بزنید تا صفحه، نمایشگر و پروفایل جدید بارگذاری شود.",
                    "هدف طراحی", MessageBoxButton.OK, MessageBoxImage.Information);
            return matches;
        }

        private void AddWidget_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var item = CatalogList.SelectedItem as WidgetCatalogItem;
            if (item == null) { MessageBox.Show("ابتدا یک ویجت از کتابخانه انتخاب کنید."); return; }
            PushUndo();
            var widget = new DashboardWidgetPlacement
            {
                Id = Guid.NewGuid().ToString("N"),
                Type = item.Type,
                Width = Math.Min(item.DefaultWidth, _layout.WidthPx),
                Height = Math.Min(item.DefaultHeight, _layout.HeightPx),
                ZIndex = _layout.Widgets.Count == 0 ? 1 : _layout.Widgets.Max(w => w.ZIndex) + 1
            };
            Point position;
            if (!FindFreePosition(widget, out position))
            {
                _undo.RemoveAt(_undo.Count - 1);
                MessageBox.Show("فضای آزاد کافی برای افزودن این ویجت وجود ندارد. اندازه بوم یا ابعاد ویجت را تغییر دهید.");
                return;
            }
            widget.X = (int)position.X;
            widget.Y = (int)position.Y;
            _layout.Widgets.Add(widget);
            SelectWidget(widget);
            MarkDirty("ویجت افزوده شد.");
            RenderCanvas();
        }

        private bool FindFreePosition(DashboardWidgetPlacement candidate, out Point position)
        {
            int stepX = Math.Max(1, _layout.GridStepX);
            int stepY = Math.Max(1, _layout.GridStepY);
            int maxX = _layout.WidthPx - candidate.Width;
            int maxY = _layout.HeightPx - candidate.Height;
            if (maxX < 0 || maxY < 0) { position = new Point(); return false; }
            int startY = Math.Min(40, maxY);
            int startX = Math.Min(40, maxX);
            if (_layout.SnapEnabled)
            {
                startY = Math.Min(maxY, DashboardLayoutValidator.SnapToGrid(startY, stepY));
                startX = Math.Min(maxX, DashboardLayoutValidator.SnapToGrid(startX, stepX));
            }
            for (int y = startY; y <= maxY; y += stepY)
            {
                for (int x = startX; x <= maxX; x += stepX)
                {
                    candidate.X = x;
                    candidate.Y = y;
                    if (!_layout.PreventOverlap || !_layout.Widgets.Any(w => DashboardLayoutValidator.Intersects(w, candidate)))
                    {
                        position = new Point(x, y);
                        return true;
                    }
                }
            }
            position = new Point(0, 0);
            return false;
        }

        private void DuplicateWidget_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            if (_selected == null) { MessageBox.Show("ابتدا یک ویجت را انتخاب کنید."); return; }
            PushUndo();
            var copy = new DashboardWidgetPlacement
            {
                Id = Guid.NewGuid().ToString("N"), Type = _selected.Type,
                Width = _selected.Width, Height = _selected.Height, ZIndex = _layout.Widgets.Max(w => w.ZIndex) + 1,
                IsVisible = true, IsLocked = false, GroupId = null
            };
            Point position;
            if (!FindFreePosition(copy, out position))
            {
                _undo.RemoveAt(_undo.Count - 1);
                MessageBox.Show("فضای آزاد کافی برای تکثیر ویجت وجود ندارد.");
                return;
            }
            copy.X = (int)position.X;
            copy.Y = (int)position.Y;
            _layout.Widgets.Add(copy);
            SelectWidget(copy);
            MarkDirty("ویجت تکثیر شد.");
            RenderCanvas();
        }

        private void DeleteWidget_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            if (_selected == null) { MessageBox.Show("ابتدا یک ویجت را انتخاب کنید."); return; }
            if (MessageBox.Show("ویجت انتخاب‌شده از این چیدمان حذف شود؟", "حذف ویجت",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            PushUndo();
            _layout.Widgets.Remove(_selected);
            _selected = null;
            ClearProperties();
            MarkDirty("ویجت حذف شد.");
            RenderCanvas();
        }

        private void ApplyCanvasSettings_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            int width, height, stepX, stepY;
            if (!TryReadInt(WidthBox.Text, out width) || !TryReadInt(HeightBox.Text, out height)
                || !TryReadInt(GridXBox.Text, out stepX) || !TryReadInt(GridYBox.Text, out stepY))
            {
                MessageBox.Show("عرض، ارتفاع و گام شبکه باید عدد صحیح معتبر باشند.");
                return;
            }
            PushUndo();
            int oldWidth = _layout.WidthPx, oldHeight = _layout.HeightPx, oldX = _layout.GridStepX, oldY = _layout.GridStepY;
            bool oldSnap = _layout.SnapEnabled, oldOverlap = _layout.PreventOverlap;
            _layout.WidthPx = width;
            _layout.HeightPx = height;
            _layout.GridStepX = stepX;
            _layout.GridStepY = stepY;
            _layout.SnapEnabled = SnapBox.IsChecked == true;
            _layout.PreventOverlap = PreventOverlapBox.IsChecked == true;
            var errors = DashboardLayoutValidator.Validate(_layout);
            if (errors.Count > 0)
            {
                _layout.WidthPx = oldWidth; _layout.HeightPx = oldHeight;
                _layout.GridStepX = oldX; _layout.GridStepY = oldY;
                _layout.SnapEnabled = oldSnap; _layout.PreventOverlap = oldOverlap;
                _undo.RemoveAt(_undo.Count - 1);
                UpdateMetaFields();
                MessageBox.Show(string.Join(Environment.NewLine, errors), "تنظیمات بوم نامعتبر است", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MarkDirty("ابعاد بوم و تنظیمات Grid تغییر کرد.");
            RenderCanvas();
        }

        private void ApplyProperties_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            if (_selected == null) { MessageBox.Show("ابتدا یک ویجت را انتخاب کنید."); return; }
            int x, y, width, height;
            if (!TryReadInt(XBox.Text, out x) || !TryReadInt(YBox.Text, out y)
                || !TryReadInt(WidgetWidthBox.Text, out width) || !TryReadInt(WidgetHeightBox.Text, out height))
            {
                MessageBox.Show("مختصات و ابعاد باید عدد صحیح معتبر باشند.");
                return;
            }
            PushUndo();
            int oldX = _selected.X, oldY = _selected.Y, oldWidth = _selected.Width, oldHeight = _selected.Height;
            if (_layout.SnapEnabled)
            {
                x = DashboardLayoutValidator.SnapToGrid(x, _layout.GridStepX);
                y = DashboardLayoutValidator.SnapToGrid(y, _layout.GridStepY);
                width = Math.Max(DashboardLayoutValidator.MinimumWidgetWidth, DashboardLayoutValidator.SnapToGrid(width, _layout.GridStepX));
                height = Math.Max(DashboardLayoutValidator.MinimumWidgetHeight, DashboardLayoutValidator.SnapToGrid(height, _layout.GridStepY));
            }
            _selected.X = x; _selected.Y = y; _selected.Width = width; _selected.Height = height;
            var errors = DashboardLayoutValidator.Validate(_layout);
            if (errors.Count > 0)
            {
                _selected.X = oldX; _selected.Y = oldY; _selected.Width = oldWidth; _selected.Height = oldHeight;
                _undo.RemoveAt(_undo.Count - 1);
                MessageBox.Show(string.Join(Environment.NewLine, errors), "مشخصات نامعتبر است", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MarkDirty("مشخصات ویجت به‌روزرسانی شد.");
            RenderCanvas();
            SelectWidget(_selected);
        }

        private void RenderCanvas()
        {
            if (_layout == null) return;
            DesignCanvas.Children.Clear();
            DesignCanvas.Width = _layout.WidthPx;
            DesignCanvas.Height = _layout.HeightPx;
            DesignCanvas.LayoutTransform = new ScaleTransform(_zoom, _zoom);
            DesignCanvas.Background = CreateGridBrush(_layout.GridStepX, _layout.GridStepY);
            CanvasSizeText.Text = _layout.WidthPx.ToString("N0", CultureInfo.InvariantCulture)
                + " × " + _layout.HeightPx.ToString("N0", CultureInfo.InvariantCulture) + " px  •  " + (int)(_zoom * 100) + "%";

            foreach (var widget in _layout.Widgets.Where(w => w.IsVisible).OrderBy(w => w.ZIndex))
            {
                var card = CreateDesignCard(widget);
                Canvas.SetLeft(card, widget.X);
                Canvas.SetTop(card, widget.Y);
                Canvas.SetZIndex(card, widget.ZIndex);
                DesignCanvas.Children.Add(card);
            }
            RefreshLayers();
            if (_selected != null) SelectWidget(_selected);
        }

        private Border CreateDesignCard(DashboardWidgetPlacement widget)
        {
            var item = FindCatalogItem(widget.Type);
            string title = item == null ? widget.Type : item.Title;
            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var titleText = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2"), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(titleText, 0);
            content.Children.Add(titleText);
            var detail = new TextBlock
            {
                Text = "پیش‌نمایش طراحی  •  داده زنده در زمان نمایش بارگذاری می‌شود",
                FontSize = 11, Foreground = Brush("#91A1AB"), TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 12, 0, 12)
            };
            Grid.SetRow(detail, 1);
            content.Children.Add(detail);
            var meta = new TextBlock
            {
                Text = widget.Type + "   |   " + widget.Width.ToString(CultureInfo.InvariantCulture)
                    + " × " + widget.Height.ToString(CultureInfo.InvariantCulture) + " px",
                FontSize = 9, Foreground = Brush("#B9D98B"), TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetRow(meta, 2);
            content.Children.Add(meta);

            var card = new Border
            {
                Width = widget.Width, Height = widget.Height, Padding = new Thickness(14),
                CornerRadius = new CornerRadius(12),
                Background = Brush("#D0182933"),
                BorderBrush = Brush(_selected != null && _selected.Id == widget.Id ? "#B9D98B" : "#52636F"),
                BorderThickness = new Thickness(_selected != null && _selected.Id == widget.Id ? 2 : 1),
                Tag = widget, Cursor = Cursors.SizeAll
            };
            card.MouseLeftButtonDown += Widget_MouseLeftButtonDown;
            card.MouseMove += Widget_MouseMove;
            card.MouseLeftButtonUp += Widget_MouseLeftButtonUp;

            var overlay = new Grid();
            overlay.Children.Add(content);
            if (!widget.IsLocked)
            {
                var grip = new Thumb
                {
                    Width = 15, Height = 15, Cursor = Cursors.SizeNWSE,
                    Background = Brush("#B9D98B"), BorderBrush = Brush("#EAF0F2"),
                    BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom, ToolTip = "برای تغییر اندازه بکشید"
                };
                grip.DragStarted += Resize_DragStarted;
                grip.DragDelta += Resize_DragDelta;
                grip.DragCompleted += Resize_DragCompleted;
                grip.Tag = widget;
                overlay.Children.Add(grip);
            }
            if (widget.IsLocked)
                card.BorderBrush = Brush("#D8B36C");
            card.Child = overlay;
            return card;
        }

        private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var card = sender as Border;
            if (card == null || FindVisualParent<Thumb>(e.OriginalSource as DependencyObject) != null) return;
            var widget = card.Tag as DashboardWidgetPlacement;
            if (widget == null) return;
            SelectWidget(widget);
            if (widget.IsLocked) { e.Handled = true; return; }
            _dragGroupWidgets = string.IsNullOrWhiteSpace(widget.GroupId)
                ? new List<DashboardWidgetPlacement> { widget }
                : _layout.Widgets.Where(w => w.GroupId == widget.GroupId).ToList();
            if (_dragGroupWidgets.Any(w => w.IsLocked))
            {
                _dragGroupWidgets.Clear();
                MessageBox.Show("یکی از اعضای این گروه قفل است؛ ابتدا قفل تمام اعضا را باز کنید.");
                e.Handled = true;
                return;
            }
            PushUndo();
            _dragStartPositions = _dragGroupWidgets.ToDictionary(w => w.Id, w => new Point(w.X, w.Y));
            _dragElement = widget;
            _dragStart = e.GetPosition(DesignCanvas);
            _dragStartX = widget.X;
            _dragStartY = widget.Y;
            _dragging = true;
            card.CaptureMouse();
            e.Handled = true;
        }

        private void Widget_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || _dragElement == null || e.LeftButton != MouseButtonState.Pressed) return;
            var point = e.GetPosition(DesignCanvas);
            int deltaX = (int)Math.Round(point.X - _dragStart.X, MidpointRounding.AwayFromZero);
            int deltaY = (int)Math.Round(point.Y - _dragStart.Y, MidpointRounding.AwayFromZero);
            if (_layout.SnapEnabled)
            {
                deltaX = DashboardLayoutValidator.SnapToGrid(deltaX, _layout.GridStepX);
                deltaY = DashboardLayoutValidator.SnapToGrid(deltaY, _layout.GridStepY);
            }

            int minX = _dragGroupWidgets.Min(w => (int)_dragStartPositions[w.Id].X);
            int minY = _dragGroupWidgets.Min(w => (int)_dragStartPositions[w.Id].Y);
            int maxX = _dragGroupWidgets.Max(w => (int)_dragStartPositions[w.Id].X + w.Width);
            int maxY = _dragGroupWidgets.Max(w => (int)_dragStartPositions[w.Id].Y + w.Height);
            deltaX = Math.Max(-minX, Math.Min(deltaX, _layout.WidthPx - maxX));
            deltaY = Math.Max(-minY, Math.Min(deltaY, _layout.HeightPx - maxY));

            foreach (var widget in _dragGroupWidgets)
            {
                var origin = _dragStartPositions[widget.Id];
                widget.X = (int)origin.X + deltaX;
                widget.Y = (int)origin.Y + deltaY;
                var card = FindCard(widget.Id);
                if (card != null)
                {
                    Canvas.SetLeft(card, widget.X);
                    Canvas.SetTop(card, widget.Y);
                }
            }
            UpdatePropertyFields();
        }

        private void Widget_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            if (_dragElement != null)
            {
                var card = FindCard(_dragElement.Id);
                if (card != null) card.ReleaseMouseCapture();
            }
            _dragElement = null;
            var errors = DashboardLayoutValidator.Validate(_layout);
            if (errors.Count > 0)
            {
                foreach (var widget in _dragGroupWidgets)
                {
                    Point origin;
                    if (_dragStartPositions.TryGetValue(widget.Id, out origin))
                    {
                        widget.X = (int)origin.X;
                        widget.Y = (int)origin.Y;
                    }
                }
                RenderCanvas();
                MessageBox.Show("این جابه‌جایی با سیاست چیدمان سازگار نیست؛ موقعیت قبلی تمام اعضای گروه بازگردانده شد.",
                    "هم‌پوشانی یا محدوده نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
                MarkDirty(_dragGroupWidgets.Count > 1 ? "گروه ویجت‌ها جابه‌جا شد." : "موقعیت ویجت تغییر کرد.");
            _dragGroupWidgets.Clear();
            _dragStartPositions.Clear();
            e.Handled = true;
        }

        private void Resize_DragStarted(object sender, DragStartedEventArgs e)
        {
            var thumb = sender as Thumb;
            var widget = thumb == null ? null : thumb.Tag as DashboardWidgetPlacement;
            if (widget == null) return;
            SelectWidget(widget);
            if (widget.IsLocked) return;
            PushUndo();
            _resizingWidget = widget;
            _resizeStartWidth = widget.Width;
            _resizeStartHeight = widget.Height;
            _resizeAccumulatedX = 0;
            _resizeAccumulatedY = 0;
        }

        private void Resize_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var thumb = sender as Thumb;
            var widget = thumb == null ? null : thumb.Tag as DashboardWidgetPlacement;
            if (widget == null || widget != _resizingWidget) return;

            // WPF raises incremental DragDelta values; accumulate them for the full gesture.
            _resizeAccumulatedX += e.HorizontalChange;
            _resizeAccumulatedY += e.VerticalChange;

            widget.Width = DashboardLayoutValidator.CalculateResizedDimension(
                _resizeStartWidth, _resizeAccumulatedX, _zoom, _layout.GridStepX,
                _layout.SnapEnabled, DashboardLayoutValidator.MinimumWidgetWidth,
                _layout.WidthPx - widget.X);
            widget.Height = DashboardLayoutValidator.CalculateResizedDimension(
                _resizeStartHeight, _resizeAccumulatedY, _zoom, _layout.GridStepY,
                _layout.SnapEnabled, DashboardLayoutValidator.MinimumWidgetHeight,
                _layout.HeightPx - widget.Y);

            var card = FindCard(widget.Id);
            if (card != null) { card.Width = widget.Width; card.Height = widget.Height; }
            UpdatePropertyFields();
        }

        private void Resize_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            var widget = _resizingWidget;
            if (widget == null) return;

            var errors = DashboardLayoutValidator.Validate(_layout);
            if (e.Canceled || errors.Count > 0)
            {
                widget.Width = _resizeStartWidth;
                widget.Height = _resizeStartHeight;
                RenderCanvas();
                if (!e.Canceled)
                    MessageBox.Show("ابعاد جدید باعث هم‌پوشانی یا خروج از محدوده می‌شود؛ اندازه قبلی بازگردانده شد.",
                        "تغییر اندازه نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else if (widget.Width != _resizeStartWidth || widget.Height != _resizeStartHeight)
                MarkDirty("اندازه ویجت تغییر کرد.");

            _resizingWidget = null;
            _resizeAccumulatedX = 0;
            _resizeAccumulatedY = 0;
        }

        private Border FindCard(string id)
        {
            return DesignCanvas.Children.OfType<Border>().FirstOrDefault(b =>
            {
                var widget = b.Tag as DashboardWidgetPlacement;
                return widget != null && widget.Id == id;
            });
        }

        private void SelectWidget(DashboardWidgetPlacement widget)
        {
            _selected = widget;
            SelectedWidgetText.Text = widget == null ? "هیچ ویجتی انتخاب نشده است"
                : widget.Type + (widget.IsLocked ? " • قفل" : "") + (widget.GroupId == null ? "" : " • گروه‌بندی‌شده");
            UpdatePropertyFields();
            if (LayerList != null && !_syncingLayerSelection)
            {
                _syncingLayerSelection = true;
                LayerList.SelectedItems.Clear();
                var layer = LayerList.Items.Cast<LayerItem>().FirstOrDefault(x => x.Widget.Id == (widget == null ? "" : widget.Id));
                if (layer != null) LayerList.SelectedItems.Add(layer);
                _syncingLayerSelection = false;
            }
            UpdateLayerBorders();
        }

        private void RefreshLayers()
        {
            if (LayerList == null || _layout == null) return;
            _syncingLayerSelection = true;
            LayerList.ItemsSource = _layout.Widgets.OrderByDescending(w => w.ZIndex).Select(w =>
            {
                var catalog = FindCatalogItem(w.Type);
                string title = catalog == null ? w.Type : catalog.Title;
                string state = (w.IsLocked ? "قفل" : "آزاد") + " • " + (w.IsVisible ? "نمایان" : "پنهان");
                if (!string.IsNullOrWhiteSpace(w.GroupId)) state += " • گروه";
                return new LayerItem { Widget = w, Title = title, Meta = "Z " + w.ZIndex.ToString(CultureInfo.InvariantCulture) + " • " + state };
            }).ToList();
            LayerList.SelectedItems.Clear();
            if (_selected != null)
            {
                var item = LayerList.Items.Cast<LayerItem>().FirstOrDefault(x => x.Widget.Id == _selected.Id);
                if (item != null) LayerList.SelectedItems.Add(item);
            }
            _syncingLayerSelection = false;
            UpdateLayerBorders();
        }

        private void LayerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingLayerSelection) return;
            if (LayerList.SelectedItems.Count == 1)
                _selected = ((LayerItem)LayerList.SelectedItems[0]).Widget;
            else _selected = null;
            SelectedWidgetText.Text = _selected == null ? "انتخاب چندگانه لایه‌ها" : _selected.Type;
            UpdatePropertyFields();
            UpdateLayerBorders();
        }

        private void UpdateLayerBorders()
        {
            var selectedIds = new HashSet<string>();
            if (LayerList != null)
                foreach (LayerItem item in LayerList.SelectedItems) selectedIds.Add(item.Widget.Id);
            foreach (var card in DesignCanvas.Children.OfType<Border>())
            {
                var item = card.Tag as DashboardWidgetPlacement;
                bool selected = item != null && selectedIds.Contains(item.Id);
                card.BorderBrush = Brush(selected ? "#B9D98B" : (item != null && item.IsLocked ? "#D8B36C" : "#52636F"));
                card.BorderThickness = new Thickness(selected ? 2 : 1);
            }
        }

        private List<DashboardWidgetPlacement> GetSelectedLayerWidgets()
        {
            var selected = LayerList.SelectedItems.Cast<object>().OfType<LayerItem>()
                .Select(x => x.Widget).Distinct().ToList();
            if (selected.Count == 0 && _selected != null) selected.Add(_selected);
            return selected;
        }

        private void MoveSelectedLayer(int direction)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count != 1) { MessageBox.Show("برای جابه‌جایی ترتیب، دقیقاً یک لایه انتخاب کنید."); return; }
            var ordered = _layout.Widgets.OrderBy(w => w.ZIndex).ToList();
            int index = ordered.FindIndex(w => w.Id == selected[0].Id);
            int next = index + direction;
            if (index < 0 || next < 0 || next >= ordered.Count) return;
            PushUndo();
            int value = ordered[index].ZIndex;
            ordered[index].ZIndex = ordered[next].ZIndex;
            ordered[next].ZIndex = value;
            NormalizeZIndexes();
            MarkDirty("ترتیب لایه تغییر کرد.");
            RenderCanvas();
        }

        private void BringForward_Click(object sender, RoutedEventArgs e) { MoveSelectedLayer(1); }
        private void SendBackward_Click(object sender, RoutedEventArgs e) { MoveSelectedLayer(-1); }

        private void BringToFront_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count != 1) { MessageBox.Show("برای تغییر ترتیب، دقیقاً یک لایه انتخاب کنید."); return; }
            PushUndo();
            selected[0].ZIndex = _layout.Widgets.Max(w => w.ZIndex) + 1;
            NormalizeZIndexes(); MarkDirty("لایه به بالاترین سطح منتقل شد."); RenderCanvas();
        }

        private void SendToBack_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count != 1) { MessageBox.Show("برای تغییر ترتیب، دقیقاً یک لایه انتخاب کنید."); return; }
            PushUndo();
            selected[0].ZIndex = _layout.Widgets.Min(w => w.ZIndex) - 1;
            NormalizeZIndexes(); MarkDirty("لایه به پایین‌ترین سطح منتقل شد."); RenderCanvas();
        }

        private void NormalizeZIndexes()
        {
            int z = 1;
            foreach (var widget in _layout.Widgets.OrderBy(w => w.ZIndex)) widget.ZIndex = z++;
        }

        private void GroupLayers_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count < 2) { MessageBox.Show("برای گروه‌بندی حداقل دو لایه انتخاب کنید (Ctrl یا Shift)."); return; }
            PushUndo();
            string groupId = Guid.NewGuid().ToString("N");
            foreach (var widget in selected) widget.GroupId = groupId;
            MarkDirty("لایه‌ها گروه‌بندی شدند."); RefreshLayers();
        }

        private void UngroupLayers_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            var groups = new HashSet<string>(selected.Where(w => !string.IsNullOrWhiteSpace(w.GroupId)).Select(w => w.GroupId));
            if (groups.Count == 0) { MessageBox.Show("لایه انتخاب‌شده عضو گروهی نیست."); return; }
            PushUndo();
            foreach (var widget in _layout.Widgets.Where(w => groups.Contains(w.GroupId))) widget.GroupId = null;
            MarkDirty("گروه‌بندی لایه‌های انتخاب‌شده لغو شد."); RefreshLayers();
        }

        private void ToggleLayerLock_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count == 0) return;
            PushUndo();
            bool lockItems = selected.Any(w => !w.IsLocked);
            foreach (var widget in selected) widget.IsLocked = lockItems;
            MarkDirty(lockItems ? "لایه‌ها قفل شدند." : "قفل لایه‌ها برداشته شد.");
            RenderCanvas();
        }

        private void ToggleLayerVisibility_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            var selected = GetSelectedLayerWidgets();
            if (selected.Count == 0) return;
            PushUndo();
            bool showItems = selected.Any(w => !w.IsVisible);
            foreach (var widget in selected) widget.IsVisible = showItems;
            MarkDirty(showItems ? "لایه‌ها نمایش داده شدند." : "لایه‌ها پنهان شدند.");
            RenderCanvas();
        }

        private void UpdatePropertyFields()
        {
            if (_selected == null) { ClearProperties(); return; }
            XBox.Text = _selected.X.ToString(CultureInfo.InvariantCulture);
            YBox.Text = _selected.Y.ToString(CultureInfo.InvariantCulture);
            WidgetWidthBox.Text = _selected.Width.ToString(CultureInfo.InvariantCulture);
            WidgetHeightBox.Text = _selected.Height.ToString(CultureInfo.InvariantCulture);
        }

        private void ClearProperties()
        {
            SelectedWidgetText.Text = "هیچ ویجتی انتخاب نشده است";
            XBox.Text = ""; YBox.Text = ""; WidgetWidthBox.Text = ""; WidgetHeightBox.Text = "";
        }

        private void ZoomBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ZoomBox == null || DesignCanvas == null || ZoomBox.SelectedItem == null) return;
            string value = Convert.ToString(ZoomBox.SelectedItem, CultureInfo.InvariantCulture).Replace("%", "");
            double percent;
            if (double.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out percent))
            {
                _zoom = Math.Max(0.25, Math.Min(0.90, percent / 100.0));
                if (_layout != null) RenderCanvas();
            }
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            if (_undo.Count == 0) return;
            _redo.Add(Serialize(_layout));
            _layout = Deserialize(_undo[_undo.Count - 1]);
            _undo.RemoveAt(_undo.Count - 1);
            _selected = null;
            _dirty = true;
            ClearProperties();
            UpdateMetaFields();
            RenderCanvas();
            MarkDirty("آخرین تغییر بازگردانی شد.");
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            if (_redo.Count == 0) return;
            _undo.Add(Serialize(_layout));
            _layout = Deserialize(_redo[_redo.Count - 1]);
            _redo.RemoveAt(_redo.Count - 1);
            _selected = null;
            _dirty = true;
            ClearProperties();
            UpdateMetaFields();
            RenderCanvas();
            MarkDirty("تغییر بازگردانده‌شده دوباره اعمال شد.");
        }

        private void PushUndo()
        {
            if (_layout == null) return;
            _undo.Add(Serialize(_layout));
            if (_undo.Count > MaximumUndoSteps) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private void UpdateMetaFields()
        {
            WidthBox.Text = _layout.WidthPx.ToString(CultureInfo.InvariantCulture);
            HeightBox.Text = _layout.HeightPx.ToString(CultureInfo.InvariantCulture);
            GridXBox.Text = _layout.GridStepX.ToString(CultureInfo.InvariantCulture);
            GridYBox.Text = _layout.GridStepY.ToString(CultureInfo.InvariantCulture);
            SnapBox.IsChecked = _layout.SnapEnabled;
            PreventOverlapBox.IsChecked = _layout.PreventOverlap;
        }

        private bool SaveDraft()
        {
            try
            {
                ApplyMetaControlsWithoutHistory();
                WidgetLayoutService.SaveDraft(_layout);
                _dirty = false;
                StatusText.Text = "پیش‌نویس با موفقیت در پایگاه داده محلی ذخیره شد.";
                VersionText.Text = "پیش‌نویس ذخیره‌شده • نسخه فعال تغییری نکرده است";
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ذخیره پیش‌نویس", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        private void ApplyMetaControlsWithoutHistory()
        {
            int width, height, stepX, stepY;
            if (!TryReadInt(WidthBox.Text, out width) || !TryReadInt(HeightBox.Text, out height)
                || !TryReadInt(GridXBox.Text, out stepX) || !TryReadInt(GridYBox.Text, out stepY))
                throw new ArgumentException("ابعاد بوم و گام شبکه باید اعداد صحیح باشند.");
            var previous = Deserialize(Serialize(_layout));
            bool changed = previous.WidthPx != width || previous.HeightPx != height
                || previous.GridStepX != stepX || previous.GridStepY != stepY
                || previous.SnapEnabled != (SnapBox.IsChecked == true)
                || previous.PreventOverlap != (PreventOverlapBox.IsChecked == true);
            _layout.WidthPx = width; _layout.HeightPx = height;
            _layout.GridStepX = stepX; _layout.GridStepY = stepY;
            _layout.SnapEnabled = SnapBox.IsChecked == true;
            _layout.PreventOverlap = PreventOverlapBox.IsChecked == true;
            var errors = DashboardLayoutValidator.Validate(_layout);
            if (errors.Count > 0)
            {
                _layout = previous;
                UpdateMetaFields();
                throw new ArgumentException(string.Join(Environment.NewLine, errors));
            }
            if (changed) MarkDirty("ابعاد بوم یا تنظیمات Grid تغییر کرد.");
        }

        private void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            SaveDraft();
        }

        private void Publish_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            try
            {
                ApplyMetaControlsWithoutHistory();
                var result = MessageBox.Show("این چیدمان پس از انتشار، نسخه فعال TV Wall برای نمایشگر، صفحه و پروفایل انتخاب‌شده خواهد شد. ادامه می‌دهید؟",
                    "انتشار چیدمان", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes) return;
                int version = WidgetLayoutService.Publish(_layout);
                _dirty = false;
                VersionText.Text = "نسخه فعال " + version.ToString(CultureInfo.InvariantCulture) + " منتشر شد.";
                StatusText.Text = "انتشار موفق؛ نسخه قبلی در تاریخچه نگهداری شد.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "انتشار چیدمان", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RestorePrevious_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            try
            {
                var previous = WidgetLayoutService.LoadPreviousVersion(_layout.DisplayKey, _layout.PageId, _layout.PrivacyProfile);
                if (previous == null)
                {
                    MessageBox.Show("نسخه منتشرشده قبلی برای این چیدمان وجود ندارد.");
                    return;
                }
                if (MessageBox.Show("نسخه قبلی به‌عنوان پیش‌نویس بارگذاری شود؟ نسخه فعال فعلی تغییر نخواهد کرد.",
                    "بازیابی نسخه قبلی", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                PushUndo();
                _layout = previous;
                _selected = null;
                ClearProperties();
                UpdateMetaFields();
                RenderCanvas();
                MarkDirty("نسخه قبلی در حالت پیش‌نویس بارگذاری شد؛ برای فعال‌سازی باید دوباره انتشار دهید.");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "بازیابی نسخه", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetMatchesLayout()) return;
            try { ApplyMetaControlsWithoutHistory(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "پیش‌نمایش", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            int targetWidth = _layout.WidthPx;
            int targetHeight = _layout.HeightPx;
            string resolution = Convert.ToString(PreviewResolutionBox.SelectedValue, CultureInfo.InvariantCulture);
            var parts = (resolution ?? "").Split('x');
            if (parts.Length == 2)
            {
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out targetWidth);
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out targetHeight);
            }
            if (targetWidth < DashboardLayoutValidator.MinimumWidth || targetHeight < DashboardLayoutValidator.MinimumHeight)
            {
                targetWidth = _layout.WidthPx; targetHeight = _layout.HeightPx;
            }
            double scale = Math.Min((double)targetWidth / _layout.WidthPx, (double)targetHeight / _layout.HeightPx);
            double offsetX = (targetWidth - _layout.WidthPx * scale) / 2.0;
            double offsetY = (targetHeight - _layout.HeightPx * scale) / 2.0;
            var canvas = new Canvas { Width = targetWidth, Height = targetHeight, Background = Brush("#101B24"), ClipToBounds = true };
            foreach (var widget in _layout.Widgets.Where(w => w.IsVisible).OrderBy(w => w.ZIndex))
            {
                var item = FindCatalogItem(widget.Type);
                var content = new StackPanel();
                content.Children.Add(new TextBlock { Text = item == null ? widget.Type : item.Title, FontSize = 18 * scale, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2"), TextWrapping = TextWrapping.Wrap });
                content.Children.Add(new TextBlock { Text = "پیش‌نمایش چیدمان • داده زنده در این پنجره بارگذاری نمی‌شود", FontSize = 11 * scale, Foreground = Brush("#91A1AB"), Margin = new Thickness(0, 12 * scale, 0, 0), TextWrapping = TextWrapping.Wrap });
                var card = new Border
                {
                    Width = widget.Width * scale, Height = widget.Height * scale,
                    Padding = new Thickness(16 * scale), CornerRadius = new CornerRadius(12 * scale),
                    Background = Brush("#D0182933"), BorderBrush = Brush("#52636F"), BorderThickness = new Thickness(1),
                    Child = content
                };
                Canvas.SetLeft(card, offsetX + widget.X * scale); Canvas.SetTop(card, offsetY + widget.Y * scale); Canvas.SetZIndex(card, widget.ZIndex);
                canvas.Children.Add(card);
            }
            var preview = new Window
            {
                Title = "پیش‌نمایش " + targetWidth.ToString(CultureInfo.InvariantCulture) + " × " + targetHeight.ToString(CultureInfo.InvariantCulture)
                    + " • مختصات مرجع " + _layout.WidthPx.ToString(CultureInfo.InvariantCulture) + " × " + _layout.HeightPx.ToString(CultureInfo.InvariantCulture)
                    + " • بدون داده عملیاتی",
                Owner = this, Width = 1280, Height = 800, MinWidth = 700, MinHeight = 500,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brush("#0B1015"), Foreground = Brush("#EAF0F2"),
                Content = new Viewbox { Stretch = Stretch.Uniform, Child = canvas, Margin = new Thickness(18) }
            };
            preview.ShowDialog();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (_dirty)
            {
                var choice = MessageBox.Show("تغییرات ذخیره نشده‌اند. بله: ذخیره پیش‌نویس / خیر: بستن بدون ذخیره / انصراف: ادامه ویرایش.",
                    "بستن طراح", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes && !SaveDraft()) return;
            }
            Close();
        }

        private void MarkDirty(string message)
        {
            _dirty = true;
            StatusText.Text = message;
            VersionText.Text = "تغییرات ذخیره‌نشده • انتشار نسخه فعال نشده است";
        }

        private WidgetCatalogItem FindCatalogItem(string type)
        {
            return (CatalogList.ItemsSource as IEnumerable<WidgetCatalogItem>)?.FirstOrDefault(x => x.Type == type);
        }

        private static DrawingBrush CreateGridBrush(int stepX, int stepY)
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brush("#101B24"), null,
                new RectangleGeometry(new Rect(0, 0, stepX, stepY))));
            var lines = new GeometryGroup();
            lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(stepX, 0)));
            lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, stepY)));
            group.Children.Add(new GeometryDrawing(null,
                new Pen(new SolidColorBrush(Color.FromArgb(48, 166, 190, 202)), 0.7), lines));
            return new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, stepX, stepY),
                ViewportUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.Fill
            };
        }

        private static T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T) return (T)child;
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        private static SolidColorBrush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        private static bool TryReadInt(string text, out int value)
        {
            string normalized = (text ?? "").Trim();
            var persian = "۰۱۲۳۴۵۶۷۸۹";
            var arabic = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                normalized = normalized.Replace(persian[i], (char)('0' + i));
                normalized = normalized.Replace(arabic[i], (char)('0' + i));
            }
            return int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static int ReadPositive(string text, int fallback)
        {
            int value;
            return TryReadInt(text, out value) && value > 0 ? value : fallback;
        }

        private string Serialize(DashboardLayoutDocument layout) { return _serializer.Serialize(layout); }
        private DashboardLayoutDocument Deserialize(string json)
        {
            return DashboardLayoutValidator.UpgradeSchema(_serializer.Deserialize<DashboardLayoutDocument>(json));
        }
    }
}
