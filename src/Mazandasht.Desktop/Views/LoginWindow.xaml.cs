using System;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class LoginWindow : Window
    {
        private const string SettingsKey = @"Software\Mazandasht\Login";

        public LoginWindow()
        {
            InitializeComponent();
            UsernameBox.ItemsSource = Database.GetLoginNames();
            try
            {
                using (var preferences = Registry.CurrentUser.OpenSubKey(SettingsKey + @"\Preferences"))
                    UsernameBox.SelectedItem = preferences?.GetValue("LastAccount") as string;
            }
            catch (Exception ex) when (IsStorageError(ex)) { /* Use the first active account. */ }
            if (UsernameBox.SelectedIndex < 0 && UsernameBox.Items.Count > 0) UsernameBox.SelectedIndex = 0;
            Loaded += (sender, args) => PasswordBox.Focus();
        }

        private string SelectedName { get { return UsernameBox.SelectedItem as string ?? ""; } }

        private static bool IsStorageError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException || ex is CryptographicException;
        }

        private void AccountChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            PasswordBox.Clear();
            RememberBox.IsChecked = false;
            ErrorText.Text = "";
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    var cipher = key?.GetValue(SelectedName) as byte[];
                    if (cipher == null) return;
                    var plain = ProtectedData.Unprotect(cipher, Encoding.UTF8.GetBytes(SelectedName), DataProtectionScope.CurrentUser);
                    try { PasswordBox.Password = Encoding.UTF8.GetString(plain); }
                    finally { Array.Clear(plain, 0, plain.Length); }
                    RememberBox.IsChecked = true;
                }
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                ErrorText.Text = "رمز ذخیره‌شده خوانده نشد. گذرواژه را وارد کنید.";
            }
        }

        private void SavePreference()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                using (var preferences = key.CreateSubKey("Preferences"))
                    preferences.SetValue("LastAccount", SelectedName);
                if (RememberBox.IsChecked != true) { key.DeleteValue(SelectedName, false); return; }
                var plain = Encoding.UTF8.GetBytes(PasswordBox.Password);
                try
                {
                    var cipher = ProtectedData.Protect(plain, Encoding.UTF8.GetBytes(SelectedName), DataProtectionScope.CurrentUser);
                    key.SetValue(SelectedName, cipher, RegistryValueKind.Binary);
                }
                finally { Array.Clear(plain, 0, plain.Length); }
            }
        }

        private void PasswordKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            e.Handled = true;
            if (!e.IsRepeat) Login_Click(sender, e);
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            var user = Database.FindUser(SelectedName);
            if (user == null || !SecurityService.VerifyPassword(PasswordBox.Password, user.Salt, user.Hash, user.Iterations))
            {
                ErrorText.Text = "نام کاربری یا گذرواژه صحیح نیست.";
                PasswordBox.Clear();
                return;
            }
            try { SavePreference(); }
            catch (Exception ex) when (IsStorageError(ex))
            {
                MessageBox.Show(this, "تغییر تنظیم ذخیرهٔ رمز انجام نشد.", "مازندشت");
            }
            Session.UserId = user.Id;
            Session.Username = user.Username;
            Session.DisplayName = user.DisplayName;
            Session.Role = user.Role;
            DialogResult = true;
        }
    }
}
