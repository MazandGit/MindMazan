using System;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class MigrationAdminWindow : Window
    {
        public MigrationAdminWindow()
        {
            InitializeComponent();
            RollbackButton.IsEnabled = Session.IsAdministrator;
            LoadState();
        }

        private void LoadState()
        {
            try
            {
                int version = MigrationRunner.GetCurrentVersion(Database.DatabasePath);
                CurrentVersionText.Text = "v" + version.ToString("D4");
                MigrationsGrid.ItemsSource = MigrationRunner.GetAppliedMigrations(Database.DatabasePath);
                RollbackButton.IsEnabled = Session.IsAdministrator && version > 1;
                RollbackStatusText.Text = version > 1
                    ? "آخرین Migration قابل بازگردانی است؛ فقط در صورت وجود Backup معتبر."
                    : "برای نسخه فعلی Rollback درون‌برنامه‌ای در دسترس نیست.";
                ErrorText.Text = "";
            }
            catch (Exception ex)
            {
                ErrorText.Text = ex.Message;
                RollbackButton.IsEnabled = false;
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) { LoadState(); }

        private void Rollback_Click(object sender, RoutedEventArgs e)
        {
            if (!Session.IsAdministrator)
            {
                MessageBox.Show("فقط مدیر اصلی مجاز است.", "دسترسی", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MessageBox.Show(
                "آخرین Migration بازگردانی می‌شود. از دیتابیس فعلی Backup ایمنی تهیه خواهد شد. پس از عملیات، این نسخه برنامه به‌دلیل تفاوت Schema اجرا نمی‌شود و باید نسخه قبلی را اجرا کنید. ادامه می‌دهید؟",
                "تأیید Rollback", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            try
            {
                string safetyBackup = MigrationRunner.RollbackLastMigration(Database.DatabasePath);
                MessageBox.Show(
                    "Rollback انجام شد. Backup ایمنی دیتابیس فعلی در مسیر زیر ذخیره شد:\n" + safetyBackup +
                    "\n\nبرنامه اکنون بسته می‌شود. برای ادامه کار نسخه قبلی نرم‌افزار را اجرا کنید.",
                    "Rollback موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                ErrorText.Text = ex.Message;
                MessageBox.Show(ex.Message, "Rollback ناموفق", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}