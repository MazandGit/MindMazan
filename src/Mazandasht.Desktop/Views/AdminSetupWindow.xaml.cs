using System;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class AdminSetupWindow : Window
    {
        public AdminSetupWindow() { InitializeComponent(); }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            string display = DisplayNameBox.Text.Trim();
            string username = UsernameBox.Text.Trim();
            string password = PasswordBox.Password;
            if (display.Length < 2 || username.Length < 3)
            { ErrorText.Text = "نام نمایشی و نام کاربری معتبر وارد کنید."; return; }
            if (password.Length < 10)
            { ErrorText.Text = "گذرواژه باید حداقل ۱۰ نویسه داشته باشد."; return; }
            if (password != ConfirmBox.Password)
            { ErrorText.Text = "تکرار گذرواژه یکسان نیست."; return; }
            try
            {
                var created = UserService.CreateInitialAdministrator(username, display, password);
                var keyWindow = new KeyDisplayWindow(created.Username, created.PrivateKey) { Owner = this };
                keyWindow.ShowDialog();
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = "ایجاد مدیر ناموفق بود: " + ex.Message; }
        }
    }
}
