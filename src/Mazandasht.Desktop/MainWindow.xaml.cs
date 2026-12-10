using System;
using System.Globalization;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop
{
    public partial class MainWindow : Window
    {
        private Views.TVWallWindow _tvWallWindow;

        public MainWindow()
        {
            InitializeComponent();
            var companyProfile = CompanyProfileService.Load();
            CompanyNameText.Text = companyProfile.DisplayName;
            CompanyProfileButton.Visibility = Session.IsAdministrator ? Visibility.Visible : Visibility.Collapsed;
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

        private void EnsureInvoiceSchema()
        {
            if (InvoiceSchemaService.IsCurrent) return;
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("ساختار فاکتور، رسید و چک هنوز با تأیید مدیر نصب نشده است. امکانات پایه برنامه در دسترس می‌ماند.",
                    "مهاجرت در انتظار مدیر", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string preview = InvoiceSchemaService.GetMigrationPreview();
            var answer = MessageBox.Show(preview + "\n\nآیا اکنون Backup محلی ساخته و مهاجرت افزایشی اعمال شود؟",
                "پیش‌نمایش و تأیید مهاجرت", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
            try
            {
                InvoiceSchemaService.Initialize();
                MessageBox.Show("مهاجرت ساختار با موفقیت انجام شد. قبض‌های تاریخی همچنان طبقه‌بندی‌نشده هستند.",
                    "مهاجرت موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("مهاجرت انجام نشد؛ ساختار قبلی حفظ شده و در صورت وجود داده، Backup قبل از تغییر ایجاد شده است.\n\n" + ex.Message,
                    "خطای مهاجرت", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool RequireInvoiceSchema()
        {
            if (InvoiceSchemaService.IsCurrent) return true;
            MessageBox.Show("این ماژول به مهاجرت ساختار نیاز دارد. مدیر باید ابتدا پیش‌نمایش مهاجرت را بررسی و تأیید کند.",
                "ماژول هنوز فعال نشده", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        private static string PersianToday()
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            return string.Format(CultureInfo.GetCultureInfo("fa-IR"), "{0:0000}/{1:00}/{2:00}", pc.GetYear(now), pc.GetMonth(now), pc.GetDayOfMonth(now));
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            EnsureInvoiceSchema();
            LoadDashboard();
            LoadParties();
            LoadBanks();
            LoadOperations();
            LoadProducts();
            LoadWeighTickets();
            LoadPendingDocuments();
            if (DisplayTopologyService.GetSecondaryScreen() != null)
                OpenTvWall_Click(this, new RoutedEventArgs());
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
        }

        private void ShowPage(string title, UIElement panel)
        {
            Workspace.SelectedItem = HomeTab;
            HomeTab.Header = title;
            HidePanels();
            PageTitle.Text = title;
            panel.Visibility = Visibility.Visible;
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

        private void EditCompanyProfile_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator)
            {
                MessageBox.Show("فقط مدیر اصلی مجاز به تغییر هویت شرکت است.", "MindMazand", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var dialog = new Views.CompanyProfileWindow { Owner = this };
            if (dialog.ShowDialog() == true)
                CompanyNameText.Text = CompanyProfileService.Load().DisplayName;
        }

        private void ShowComingSoon(string title, string description)
        {
            ComingSoonTitle.Text = title;
            ComingSoonDescription.Text = description;
            ShowPage(title, ComingSoonPanel);
        }

        private void NavWeigh_Click(object sender, RoutedEventArgs e)
        {
            ShowPage("دفتر باسکول", WeighPanel);
            if(TicketEditor.Content==null) NewTicketEditor();
            LoadWeighTickets();
        }
        private void NavPurchase_Click(object sender, RoutedEventArgs e) { OpenPurchaseInvoice(); }
        private void NavSales_Click(object sender, RoutedEventArgs e) { OpenSalesInvoice(); }
        private void NavSorting_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("سورتینگ", "Batch ورودی، درجه‌بندی، خروجی محصول، ضایعات، افت و راندمان قابل تطبیق."); }
        private void NavInventory_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("انبار", "دفتر گردش موجودی، ورود/خروج، انتقال، تعدیل مجاز و موجودی به تفکیک محصول و Batch."); }
        private void NavBaskets_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("گردش سبد", "تحویل، برگشت، انتقال دوطرفه، مانده نزد اشخاص و کنترل مغایرت سبد."); }
        private void NavCheques_Click(object sender, RoutedEventArgs e) { OpenChequeRegister(); }
        private void NavAccounting_Click(object sender, RoutedEventArgs e)
        { ShowComingSoon("حسابداری دوطرفه", "دفتر روزنامه، کل و معین، Posting Rules، تراز آزمایشی، ترازنامه و سود و زیان."); }
        private void NavReports_Click(object sender, RoutedEventArgs e)
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
            {
                MessageBox.Show("دسترسی به گزارش‌های مالی و عملکردی فقط برای مدیر مجاز است.",
                    "کنترل دسترسی", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            OpenTab("عملکرد فروشندگان", () => new Views.SellerPerformanceWindow());
        }

        private void NavWidgetDesigner_Click(object sender, RoutedEventArgs e)
        {
            var window = new Views.WidgetDesignerWindow { Owner = this };
            window.ShowDialog();
        }

        private void QuickAdd_Click(object sender, RoutedEventArgs e)
        {
            var actions = new Views.QuickActionsWindow { Owner = this };
            if (actions.ShowDialog() != true) return;
            if (actions.SelectedAction == "PARTY") OpenPartyQuickAdd();
            else if (actions.SelectedAction == "PRODUCT") OpenProductQuickAdd();
            else if (actions.SelectedAction == "WEIGH") OpenWeighTicket();
            else if (actions.SelectedAction == "PURCHASE") OpenPurchaseInvoice();
            else if (actions.SelectedAction == "SALES") OpenSalesInvoice();
            else if (actions.SelectedAction == "CHEQUES") OpenChequeRegister();
            else if (actions.SelectedAction == "DOCUMENT") OpenQuickDocument();
        }

        private void OpenTab(string title, Func<Views.DeskPage> create)
        {
            foreach (TabItem item in Workspace.Items)
                if (Equals(item.Tag, title)) { Workspace.SelectedItem = item; return; }
            var page = create();
            var tab = new TabItem { Tag = title, Content = page };
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
            var close = new Button { Content = "×", ToolTip = "بستن سربرگ", Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(6,0,0,0) };
            header.Children.Add(close);
            tab.Header = header;
            Action finish = () => { Workspace.Items.Remove(tab); LoadWeighTickets(); LoadDashboard(); };
            page.CloseRequested += (s,e) => finish();
            close.Click += (s,e) => finish();
            Workspace.Items.Add(tab);
            Workspace.SelectedItem = tab;
        }
        private Views.WeighTicketWindow NewTicketEditor()
        {
            var form=new Views.WeighTicketWindow();
            form.Saved += (s,e) => { LoadWeighTickets();LoadDashboard(); };
            TicketEditor.Content=form;
            return form;
        }
        private void EditTicket(object s,RoutedEventArgs e) { NewTicketEditor().SetRow((WeighTicketRow)((Button)s).DataContext,true); }
        private void DuplicateTicket(object s,RoutedEventArgs e) { NewTicketEditor().SetRow((WeighTicketRow)((Button)s).DataContext,false); }
        private void CancelTicket(object s,RoutedEventArgs e)
        {
            var row=(WeighTicketRow)((Button)s).DataContext;
            if(MessageBox.Show("قبض "+row.DocumentNo+" لغو شود؟","دفتر باسکول",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try {
                using(var db=Database.Open()) using(var tx=db.BeginTransaction())
                using(var cmd=db.CreateCommand()){
                    cmd.Transaction=tx;
                    cmd.CommandText="UPDATE Documents SET Status='CANCELLED' WHERE Id=@id AND DocumentType='WEIGH' AND Status='REVIEW' AND (CreatedBy=@u OR @manager=1)";
                    cmd.Parameters.AddWithValue("@id",row.DocumentId);cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@manager",Session.IsAdministrator||Session.Role=="MANAGER"?1:0);
                    if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("قبض قابل لغو نیست.");
                    cmd.CommandText="INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details) VALUES(@u,'CANCEL','WeighTicket',@id,@date,@no)";
                    cmd.Parameters.AddWithValue("@date",DateTime.Now.ToString("o"));cmd.Parameters.AddWithValue("@no",row.DocumentNo);cmd.ExecuteNonQuery();tx.Commit();
                }
                LoadWeighTickets();LoadDashboard();
            } catch(Exception ex){MessageBox.Show(ex.Message);}
        }
        private void OpenTransactions_Click(object s,RoutedEventArgs e){OpenTab("دفتر تراکنش",()=>new Views.EntryLedger(false));}
        private void OpenEmployees_Click(object s,RoutedEventArgs e){
            if(!Session.IsAdministrator && Session.Role!="MANAGER"){MessageBox.Show("دسترسی مدیر لازم است.");return;}
            OpenTab("دفتر کارکنان",()=>new Views.EntryLedger(true));
        }
        private void OpenMoney_Click(object sender, RoutedEventArgs e)
        {
            OpenTab("درآمد و انعام باسکول", () => new Views.WeighMoneyWindow());
        }

        private void OpenWeighTicket()
        {
            ShowPage("دفتر باسکول", WeighPanel);
            NewTicketEditor();
        }

        private void OpenPurchaseInvoice()
        {
            if (!RequireInvoiceSchema()) return;
            OpenTab("فاکتور خرید", () => new Views.PurchaseInvoiceWindow());
        }

        private void OpenSalesInvoice()
        {
            if (!RequireInvoiceSchema()) return;
            OpenTab("فاکتور فروش", () => new Views.SalesInvoiceWindow());
        }

        private void OpenChequeRegister()
        {
            if (!RequireInvoiceSchema()) return;
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("دسترسی به دفتر چک‌ها فقط برای مدیر مجاز است.", "دسترسی محدود", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            OpenTab("دفتر چک‌ها", () => new Views.ChequeRegisterWindow());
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
            OpenTab("ثبت سند", () => new Views.QuickDocumentWindow());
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
            var dialog = new OpenFileDialog { Filter = "MindMazand SQLite Backup (*.db)|*.db", CheckFileExists = true, Multiselect = false };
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

        private void OpenTvWall_Click(object sender, RoutedEventArgs e)
        {
            if (_tvWallWindow != null)
            {
                if (_tvWallWindow.IsVisible) { _tvWallWindow.Activate(); return; }
                _tvWallWindow = null;
            }

            var window = new Views.TVWallWindow { Owner = this };
            var secondary = DisplayTopologyService.GetSecondaryScreen();
            if (secondary != null)
            {
                DisplayTopologyService.PlaceOnScreen(window, secondary);
            }
            else
            {
                if (MessageBox.Show("نمایشگر دوم شناسایی نشد. آیا پنجره پیش‌نمایش TV Wall روی نمایشگر اصلی باز شود؟",
                    "نمایشگر دوم", MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes)
                    return;
                window.Topmost = false;
                window.WindowState = WindowState.Normal;
                window.Width = 1280;
                window.Height = 720;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            _tvWallWindow = window;
            _tvWallWindow.Closed += delegate { _tvWallWindow = null; };
            _tvWallWindow.Show();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("از نرم‌افزار خارج می‌شوید؟", "خروج", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                Application.Current.Shutdown();
        }
    }
}
