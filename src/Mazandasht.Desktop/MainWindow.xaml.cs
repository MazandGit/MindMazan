using System.Linq;
using System;
using System.Globalization;
using Mazandasht.Desktop.Views;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            SelectSection(HomeTabs);
            UserNameText.Text = Session.DisplayName + "  ·  " + Session.Role;
            SettingsUserText.Text = Session.DisplayName + " (" + Session.Username + ")";
            DatabasePathText.Text = Database.DatabasePath;
            BackupFolderBox.Text = BackupService.GetBackupFolder();
            KeepPerMonthBox.Text = BackupService.GetKeepPerMonth().ToString(CultureInfo.InvariantCulture);
            MaxCopiesBox.Text = BackupService.GetMaxCopies().ToString(CultureInfo.InvariantCulture);
            TodayText.Text = PersianToday();
            ApproveSelectedButton.IsEnabled = Session.IsAdministrator || Session.Role == "MANAGER";
            ApproveSelectedButton.Visibility = (Session.IsAdministrator || Session.Role == "MANAGER") ? Visibility.Visible : Visibility.Collapsed;
            UserManagementButton.Visibility = Session.IsAdministrator ? Visibility.Visible : Visibility.Collapsed;
            ResetDatabaseButton.Visibility = Session.IsAdministrator ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string PersianToday()
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            return string.Format(CultureInfo.GetCultureInfo("fa-IR"), "{0:0000}/{1:00}/{2:00}", pc.GetYear(now), pc.GetMonth(now), pc.GetDayOfMonth(now));
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadDashboard();
            LoadParties();
            LoadBanks();
            LoadOperations();
            LoadProducts();
            LoadWeighTickets();
        }

        private TabControl activeTabs;
        private PendingDocumentRow[] pending = new PendingDocumentRow[0];

        private void SelectSection(TabControl tabs)
        {
            if (activeTabs != null) activeTabs.Visibility = Visibility.Collapsed;
            activeTabs = tabs;
            tabs.Visibility = Visibility.Visible;
            PageTitle.Text = (string)tabs.Tag;
            foreach (Button button in SectionButtons.Children)
                button.Background = (System.Windows.Media.Brush)FindResource(
                    tabs.Name == (string)button.Tag + "Tabs" ? "Emerald" : "PanelLight");
            if (tabs == ReportsTabs) LoadPendingDocuments();
        }

        private void Section_Click(object sender, RoutedEventArgs e)
        {
            var key = (string)((Button)sender).Tag;
            SelectSection((TabControl)FindName(key + "Tabs"));
        }

        internal void OpenEditor(string title, WorkspaceForm form, Action afterSave)
        {
            var tabs = activeTabs;
            var previous = tabs.SelectedItem;
            var close = new Button { Content = "×", Padding = new Thickness(5, 0, 5, 0), ToolTip = "بستن فرم" };
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new TextBlock { Text = title, Margin = new Thickness(4) });
            header.Children.Add(close);
            var tab = new TabItem { Header = header, Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            Action remove = () =>
            {
                bool selected = tab.IsSelected;
                tabs.Items.Remove(tab);
                if (selected) tabs.SelectedItem = tabs.Items.Contains(previous) ? previous : tabs.Items[0];
            };
            close.Click += (sender, args) =>
            {
                if (MessageBox.Show(this, "فرم «" + title + "» بدون ذخیره بسته شود؟", "بستن فرم",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    remove();
            };
            form.Saved += () =>
            {
                remove();
                afterSave();
                if (form is PartyQuickAddWindow) LoadParties();
                if (form is ProductQuickAddWindow || form is ProductGroupQuickAddWindow) LoadProducts();
            };
            tabs.Items.Add(tab);
            tabs.SelectedItem = tab;
        }

        private void LoadDashboard()
        {
            var s = Database.GetDashboardStats();
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            PendingDocsText.Text = s.PendingDocuments.ToString("N0", culture);
            TodayWeighText.Text = s.TodayWeighTickets.ToString("N0", culture);
            TodayWeightText.Text = s.TodayNetKg.ToString("N2", culture) + " kg";
            PartyCountText.Text = s.ActiveParties.ToString("N0", culture);
            LoadPendingDocuments();
        }

        private void LoadParties() { PartiesGrid.ItemsSource = Database.GetParties(); }
        private void LoadBanks() { BanksGrid.ItemsSource = Database.GetBanks(); }
        private void LoadOperations() { OperationsGrid.ItemsSource = Database.GetOperationTypes(); }
        private void LoadProducts()
        {
            ProductGroupsGrid.ItemsSource = MasterDataService.GetProductGroups();
            ProductsGrid.ItemsSource = MasterDataService.GetProducts();
        }
        private void LoadWeighTickets() { WeighTicketsGrid.ItemsSource = WeighbridgeService.GetRecentTickets(200); }
        private void LoadPendingDocuments()
        {
            pending = DocumentService.GetPending().ToArray();
            PendingDocumentsGrid.ItemsSource = pending;
            FilterReport();
        }

        private static string SearchKey(string value)
        {
            return new string((value ?? "").Trim().Select(c =>
                c >= '۰' && c <= '۹' ? (char)('0' + c - '۰') :
                c >= '٠' && c <= '٩' ? (char)('0' + c - '٠') : c).ToArray())
                .Replace('ي', 'ی').Replace('ك', 'ک');
        }

        private void SearchReport(object sender, TextChangedEventArgs e) { FilterReport(); }

        private void FilterReport()
        {
            if (ReportGrid == null) return;
            string query = SearchKey(ReportQuery.Text);
            var results = pending.Where(row =>
                SearchKey(row.DocumentNo + " " + row.DocumentType + " " + row.PartyName)
                    .IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            ReportGrid.ItemsSource = results;
            ResultCount.Text = results.Count + " از " + pending.Length + " سند";
        }

        private void NavBanks_Click(object sender, RoutedEventArgs e) { SelectSection(CatalogTabs); CatalogTabs.SelectedIndex = 2; }
        private void NavOperations_Click(object sender, RoutedEventArgs e) { SelectSection(CatalogTabs); CatalogTabs.SelectedIndex = 3; }
        private void QuickAdd_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = (Button)sender, FlowDirection = FlowDirection.RightToLeft };
            AddAction(menu, "طرف حساب جدید", NewParty_Click);
            AddAction(menu, "محصول جدید", NewProduct_Click);
            AddAction(menu, "قبض باسکول", NewWeighTicket_Click);
            AddAction(menu, "سند برای بررسی", (s, args) =>
            {
                SelectSection(HomeTabs);
                OpenEditor("ثبت سند", new QuickDocumentWindow(), LoadDashboard);
            });
            menu.IsOpen = true;
        }

        private static void AddAction(ContextMenu menu, string title, RoutedEventHandler handler)
        {
            var item = new MenuItem { Header = title };
            item.Click += handler;
            menu.Items.Add(item);
        }

        private void NewWeighTicket_Click(object sender, RoutedEventArgs e)
        {
            SelectSection(ScaleTabs);
            OpenEditor("ثبت قبض", new WeighTicketWindow(), () => { LoadWeighTickets(); LoadDashboard(); });
        }

        private void RefreshWeigh_Click(object sender, RoutedEventArgs e) { LoadWeighTickets(); }
        private void NewProduct_Click(object sender, RoutedEventArgs e)
        {
            SelectSection(CatalogTabs);
            OpenEditor("تعریف محصول", new ProductQuickAddWindow(), () => { });
        }

        private void NewProductGroup_Click(object sender, RoutedEventArgs e)
        {
            SelectSection(CatalogTabs);
            OpenEditor("تعریف گروه", new ProductGroupQuickAddWindow(), () => { });
        }

        private void ApproveSelected_Click(object sender, RoutedEventArgs e)
        {
            var row = PendingDocumentsGrid.SelectedItem as PendingDocumentRow;
            if (row == null) { MessageBox.Show("ابتدا یک سند از صف بررسی انتخاب کنید."); return; }
            if (!(Session.IsAdministrator || Session.Role == "MANAGER"))
            { MessageBox.Show("مجوز تأیید سند را ندارید."); return; }
            if (MessageBox.Show("سند " + row.DocumentNo + " تأیید شود؟", "تأیید مدیر", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                DocumentService.Approve(row.Id);
                LoadDashboard();
                MessageBox.Show("وضعیت سند تأیید شد. ثبت آثار مالی و انباری هر ماژول تا تکمیل Posting Engine جداگانه کنترل می‌شود.",
                    "مازندشت", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
        private void NewParty_Click(object sender, RoutedEventArgs e)
        {
            SelectSection(CatalogTabs);
            OpenEditor("تعریف طرف حساب", new PartyQuickAddWindow(), LoadDashboard);
        }

        private void RefreshParties_Click(object sender, RoutedEventArgs e) { LoadParties(); }
        private void Refresh_Click(object sender, RoutedEventArgs e) { LoadDashboard(); }

        private void CurrencyToggle_Checked(object sender, RoutedEventArgs e)
        {
            CurrencyToggle.Content = "نمایش ریال";
        }

        private void CurrencyToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            CurrencyToggle.Content = "نمایش تومان";
        }

        private void ResetDatabase_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); return; }
            OpenEditor("پاکسازی داده‌ها", new ResetPreviewWindow(), () =>
            {
                foreach (var section in new[] { HomeTabs, CatalogTabs, ScaleTabs, SettingsTabs })
                    for (int i = section.Items.Count - 1; i >= 0; i--)
                        if (((TabItem)section.Items[i]).Header is StackPanel) section.Items.RemoveAt(i);
                LoadDashboard();
                LoadParties();
                LoadProducts();
                LoadWeighTickets();
                LoadBanks();
                LoadOperations();
                MessageBox.Show("پاکسازی با موفقیت انجام شد؛ Backup قبل از عملیات ذخیره شده است.", "مازندشت",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }

        private void UserManagement_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); return; }
            OpenEditor("مدیریت کاربران", new UserManagementWindow(), () => { });
        }

        private void SaveBackupSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int perMonth, maxCopies;
                if (!int.TryParse(KeepPerMonthBox.Text, out perMonth) || !int.TryParse(MaxCopiesBox.Text, out maxCopies))
                    throw new ArgumentException("تعداد نسخه‌ها باید عدد صحیح باشد.");
                BackupService.SetBackupFolder(BackupFolderBox.Text);
                BackupService.SetRetention(perMonth, maxCopies);
                BackupStatusText.Text = "تنظیمات پشتیبان‌گیری ذخیره شد.";
            }
            catch (Exception ex) { BackupStatusText.Text = "خطا: " + ex.Message; }
        }

        private void RestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); return; }
            var dialog = new OpenFileDialog { Filter = "MAZANDASHT SQLite Backup (*.db)|*.db", CheckFileExists = true, Multiselect = false };
            if (dialog.ShowDialog(this) != true) return;
            if (MessageBox.Show("دیتابیس جاری ابتدا Backup می‌شود و سپس با فایل انتخاب‌شده جایگزین خواهد شد. پس از بازیابی، برنامه برای ورود مجدد بسته می‌شود. ادامه می‌دهید؟",
                "تأیید بازیابی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var before = BackupService.RestoreBackup(dialog.FileName);
                MessageBox.Show("بازیابی انجام شد. نسخه قبل از بازیابی در مسیر زیر محفوظ است:\n" + before.FilePath +
                    "\n\nاکنون نرم‌افزار بسته می‌شود؛ برای ورود مجدد از اطلاعات حساب موجود در نسخه بازیابی‌شده استفاده کنید.",
                    "بازیابی موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                Application.Current.Shutdown();
            }
            catch (Exception ex) { BackupStatusText.Text = "بازیابی ناموفق: " + ex.Message; }
        }

        private void BackupNow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = BackupService.CreateBackup();
                BackupStatusText.Text = "پشتیبان معتبر ایجاد شد: " + result.FilePath + " | SHA-256: " + result.Sha256;
            }
            catch (Exception ex) { BackupStatusText.Text = "پشتیبان‌گیری ناموفق: " + ex.Message; }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel) return;
            int openForms = new[] { HomeTabs, CatalogTabs, ScaleTabs, ReportsTabs, SettingsTabs }
                .Sum(section => section.Items.OfType<TabItem>().Count(tab => tab.Header is StackPanel));
            string question = openForms > 0
                ? openForms + " فرم باز است. با خروج، تغییرات ذخیره‌نشده از دست می‌رود. خارج می‌شوید؟"
                : "از نرم‌افزار خارج می‌شوید؟";
            e.Cancel = MessageBox.Show(this, question, "خروج", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes;
        }
    }
}
