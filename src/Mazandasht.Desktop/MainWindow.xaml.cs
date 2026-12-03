using System;
using System.Globalization;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop
{
    public partial class MainWindow : Window
    {
        private Views.InvoiceWorkbenchWindow _invoiceWorkspace;
        private Views.WorkforceWindow _workforceWorkspace;
        private Views.FinanceOperationsWindow _financeWorkspace;
        private Views.AccountingWorkbenchWindow _accountingWorkspace;
        private Views.WeighbridgeOperationWindow _weighbridgeEntryWorkspace;
        private Action _workspaceBackAction;
        public MainWindow()
        {
            InitializeComponent();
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
            WeighbridgeRuntime.Start();
            LoadDashboard();
            LoadParties();
            LoadBanks();
            LoadOperations();
            LoadProducts();
            LoadWeighTickets();
            LoadPendingDocuments();
        }

        private void HidePanels()
        {
            DashboardPanel.Visibility = Visibility.Collapsed;
            PartiesPanel.Visibility = Visibility.Collapsed;
            BanksPanel.Visibility = Visibility.Collapsed;
            OperationsPanel.Visibility = Visibility.Collapsed;
            ComingSoonPanel.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Collapsed;
            ProductsPanel.Visibility = Visibility.Collapsed;
            WeighPanel.Visibility = Visibility.Collapsed;
            WorkspaceHost.Visibility = Visibility.Collapsed;
        }

        private void ShowPage(string title, UIElement panel)
        {
            HidePanels();
            PageTitle.Text = title;
            panel.Visibility = Visibility.Visible;
        }

        private void ShowWorkspacePage(string title, UIElement content, Action backAction)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            HidePanels();
            PageTitle.Text = title;
            _workspaceBackAction = backAction ?? (() => NavDashboard_Click(this, new RoutedEventArgs()));
            WorkspaceHost.Content = content;
            WorkspaceHost.Visibility = Visibility.Visible;
        }

        private void WorkspacePage_RequestClose(object sender, EventArgs e)
        {
            if (_workspaceBackAction != null) _workspaceBackAction();
            else NavDashboard_Click(this, new RoutedEventArgs());
        }

        private void WorkspaceDataChanged(object sender, EventArgs e)
        {
            LoadDashboard();
            LoadWeighTickets();
            LoadPendingDocuments();
        }

        private void AccountingFinanceRequested(object sender, EventArgs e)
        {
            NavCheques_Click(this, new RoutedEventArgs());
        }

        private void WeighbridgeWorkspace_TicketSaved(object sender, EventArgs e)
        {
            string ticketNo = _weighbridgeEntryWorkspace == null ? "" : _weighbridgeEntryWorkspace.CreatedTicketNo;
            NavWeigh_Click(this, new RoutedEventArgs());
            LoadDashboard();
            MessageBox.Show("قبض باسکول " + ticketNo + " با وضعیت REVIEW ثبت شد.", "مازندشت",
                MessageBoxButton.OK, MessageBoxImage.Information);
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
        private void LoadPendingDocuments() { PendingDocumentsGrid.ItemsSource = DocumentService.GetPending(); }

        private void NavDashboard_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("داشبورد مدیریتی", DashboardPanel);
            LoadDashboard();
        }

        private void NavParties_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("اشخاص و طرف‌حساب‌ها", PartiesPanel);
            LoadParties();
        }

        private void NavBanks_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("بانک‌های پایه", BanksPanel);
            LoadBanks();
        }

        private void NavOperations_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("رجیستری انواع عملیات", OperationsPanel);
            LoadOperations();
        }

        private void NavProducts_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("محصولات و گروه‌ها", ProductsPanel);
            LoadProducts();
        }

        private void NavSettings_Click(object sender, RoutedEventArgs e) { ShowPage("تنظیمات", SettingsPanel); }

        private void ShowComingSoon(string title, string description)
        {
            ComingSoonTitle.Text = title;
            ComingSoonDescription.Text = description;
            ShowPage(title, ComingSoonPanel);
        }

        private void NavWeigh_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("دفتر باسکول", WeighPanel);
            LoadWeighTickets();
        }
        private void NavPurchase_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceWorkspace == null)
            {
                _invoiceWorkspace = new Views.InvoiceWorkbenchWindow();
                _invoiceWorkspace.RequestClose += WorkspacePage_RequestClose;
                _invoiceWorkspace.DataChanged += WorkspaceDataChanged;
            }
            _invoiceWorkspace.StartOnSale = false;
            ShowWorkspacePage("فاکتور خرید", _invoiceWorkspace, () => NavDashboard_Click(this, new RoutedEventArgs()));
        }
        private void NavSales_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceWorkspace == null)
            {
                _invoiceWorkspace = new Views.InvoiceWorkbenchWindow();
                _invoiceWorkspace.RequestClose += WorkspacePage_RequestClose;
                _invoiceWorkspace.DataChanged += WorkspaceDataChanged;
            }
            _invoiceWorkspace.StartOnSale = true;
            ShowWorkspacePage("فاکتور فروش", _invoiceWorkspace, () => NavDashboard_Click(this, new RoutedEventArgs()));
        }
        private void NavWorkforce_Click(object sender, RoutedEventArgs e)
        {
            if (_workforceWorkspace == null)
            {
                _workforceWorkspace = new Views.WorkforceWindow();
                _workforceWorkspace.RequestClose += WorkspacePage_RequestClose;
                _workforceWorkspace.DataChanged += WorkspaceDataChanged;
            }
            ShowWorkspacePage("کارکرد روزانه", _workforceWorkspace, () => NavDashboard_Click(this, new RoutedEventArgs()));
        }
        private void NavSorting_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("سورتینگ", "Batch ورودی، درجه‌بندی، خروجی محصول، ضایعات، افت و راندمان قابل تطبیق."); }
        private void NavInventory_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("انبار", "دفتر گردش موجودی، ورود/خروج، انتقال، تعدیل مجاز و موجودی به تفکیک محصول و Batch."); }
        private void NavBaskets_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("گردش سبد", "تحویل، برگشت، انتقال دوطرفه، مانده نزد اشخاص و کنترل مغایرت سبد."); }
        private void NavCheques_Click(object sender, RoutedEventArgs e)
        {
            if (_financeWorkspace == null)
            {
                _financeWorkspace = new Views.FinanceOperationsWindow();
                _financeWorkspace.RequestClose += WorkspacePage_RequestClose;
                _financeWorkspace.DataChanged += WorkspaceDataChanged;
            }
            ShowWorkspacePage("هزینه‌ها و چک‌ها", _financeWorkspace, () => NavDashboard_Click(this, new RoutedEventArgs()));
        }
        private void NavAccounting_Click(object sender, RoutedEventArgs e)
        {
            if (_accountingWorkspace == null)
            {
                _accountingWorkspace = new Views.AccountingWorkbenchWindow();
                _accountingWorkspace.RequestClose += WorkspacePage_RequestClose;
                _accountingWorkspace.FinanceRequested += AccountingFinanceRequested;
                _accountingWorkspace.DataChanged += WorkspaceDataChanged;
            }
            ShowWorkspacePage("حسابداری و دفتر کل", _accountingWorkspace, () => NavDashboard_Click(this, new RoutedEventArgs()));
        }
        private void NavReports_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("گزارش‌ها", "گزارش‌های عملیاتی و مالی فقط از داده قطعی پایگاه داده ساخته خواهند شد؛ در این نسخه نمودار نمایشی وجود ندارد."); }

        private void QuickAdd_Click(object sender, RoutedEventArgs e)
        {
            var actions = new Views.QuickActionsWindow { Owner = this };
            if (actions.ShowDialog() != true) return;
            if (actions.SelectedAction == "PARTY") OpenPartyQuickAdd();
            else if (actions.SelectedAction == "PRODUCT") OpenProductQuickAdd();
            else if (actions.SelectedAction == "WEIGH") OpenWeighTicket();
            else if (actions.SelectedAction == "DOCUMENT") OpenQuickDocument();
        }

        private void OpenWeighTicket()
        {
            if (_weighbridgeEntryWorkspace == null)
            {
                _weighbridgeEntryWorkspace = new Views.WeighbridgeOperationWindow();
                _weighbridgeEntryWorkspace.RequestClose += WorkspacePage_RequestClose;
                _weighbridgeEntryWorkspace.TicketSaved += WeighbridgeWorkspace_TicketSaved;
            }
            ShowWorkspacePage("ثبت عملیات باسکول", _weighbridgeEntryWorkspace,
                () => NavWeigh_Click(this, new RoutedEventArgs()));
        }

        private void NewWeighTicket_Click(object sender, RoutedEventArgs e) { OpenWeighTicket(); }
        private void RefreshWeigh_Click(object sender, RoutedEventArgs e) { LoadWeighTickets(); }

        private void OpenProductQuickAdd()
        {
            var dialog = new Views.ProductQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadProducts();
                MessageBox.Show("محصول با کد " + dialog.CreatedCode + " تعریف شد.", "مازندشت",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void NewProduct_Click(object sender, RoutedEventArgs e) { OpenProductQuickAdd(); }

        private void NewProductGroup_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Views.ProductGroupQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadProducts();
                MessageBox.Show("گروه محصول با کد " + dialog.CreatedCode + " تعریف شد.", "مازندشت",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OpenQuickDocument()
        {
            var dialog = new Views.QuickDocumentWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadDashboard();
                MessageBox.Show("سند با شناسه داخلی " + dialog.CreatedDocumentId + " در صف بررسی مدیر ثبت شد. هیچ اثر قطعی مالی/انباری هنوز ایجاد نشده است.",
                    "مازندشت", MessageBoxButton.OK, MessageBoxImage.Information);
            }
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
        private void NewParty_Click(object sender, RoutedEventArgs e) { OpenPartyQuickAdd(); }

        private void OpenPartyQuickAdd()
        {
            var dialog = new Views.PartyQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadParties();
                LoadDashboard();
                MessageBox.Show("طرف حساب با کد " + dialog.CreatedCode + " ثبت شد.", "مازندشت",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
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
            var dialog = new Views.ResetPreviewWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadDashboard();
                LoadParties();
                LoadProducts();
                LoadWeighTickets();
                LoadBanks();
                LoadOperations();
                MessageBox.Show("پاکسازی با موفقیت انجام شد؛ Backup قبل از عملیات ذخیره شده است.", "مازندشت",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void UserManagement_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); return; }
            var dialog = new Views.UserManagementWindow { Owner = this };
            dialog.ShowDialog();
        }

        private void WeighbridgeSettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Views.WeighbridgeSettingsWindow { Owner = this };
            dialog.ShowDialog();
        }

        private void MigrationAdmin_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); return; }
            var dialog = new Views.MigrationAdminWindow { Owner = this };
            dialog.ShowDialog();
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
            if (MessageBox.Show("از نرم‌افزار خارج می‌شوید؟", "خروج", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                Application.Current.Shutdown();
        }
    }
}
