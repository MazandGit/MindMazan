using System;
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
            try
            {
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
                main.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("راه‌اندازی مازندشت ناموفق بود:\n" + ex.Message,
                    "MAZANDASHT", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }
    }
}
