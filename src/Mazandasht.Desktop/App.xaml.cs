using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using Mazandasht.Desktop.Services;
using Mazandasht.Desktop.Views;

namespace Mazandasht.Desktop
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var fa = CultureInfo.GetCultureInfo("fa-IR");
            Thread.CurrentThread.CurrentCulture = fa;
            Thread.CurrentThread.CurrentUICulture = fa;
            try
            {
                // Startup dialogs close before the dashboard becomes the main window.
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Database.Initialize();
                if (!Database.HasAdministrator())
                {
                    var setup = new AdminSetupWindow();
                    if (setup.ShowDialog() != true) { Shutdown(); return; }
                }

                var login = new LoginWindow();
                if (login.ShowDialog() != true) { Shutdown(); return; }

                var main = new MainWindow();
                MainWindow = main;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                main.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("راه‌اندازی MindMazand ناموفق بود:\n" + ex.Message,
                    "MindMazand", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (Session.UserId > 0)
            {
                try { BackupService.CreateBackup(); }
                catch (Exception ex)
                {
                    MessageBox.Show("پشتیبان‌گیری خودکار هنگام خروج ناموفق بود. مسیر و فضای مقصد را بررسی کنید.\n" + ex.Message,
                        "هشدار پشتیبان‌گیری", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            base.OnExit(e);
        }
    }
}
