using System.Windows;
using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class LoginWindow : Window
    {
        private bool loading;
        private string SelectedUser { get { return UsernameBox.SelectedItem as string; } }
        private string CredentialPath()
        {
            using (var hash = SHA256.Create())
            {
                string key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(SelectedUser))).Replace("-", "");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindMazand", "Credentials", key);
            }
        }
        public LoginWindow()
        {
            InitializeComponent();
            using (var db = Database.Open())
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "SELECT Username FROM AppUsers WHERE IsActive=1 ORDER BY Username";
                using (var rows = cmd.ExecuteReader()) while (rows.Read()) UsernameBox.Items.Add(rows.GetString(0));
            }
            if (UsernameBox.Items.Count > 0) UsernameBox.SelectedIndex = 0;
            Loaded += delegate { PasswordBox.Focus(); };
        }
        private void UserChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PasswordBox == null) return;
            loading = true;
            try {
                PasswordBox.Clear();
                Remember.IsChecked = false;
                if (SelectedUser == null || !File.Exists(CredentialPath())) return;
                PasswordBox.Password = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(CredentialPath()), Encoding.UTF8.GetBytes(SelectedUser), DataProtectionScope.CurrentUser));
                Remember.IsChecked = true;
            } catch (Exception ex) { ErrorText.Text = "خواندن رمز ذخیره‌شده ممکن نشد. " + ex.Message; }
            finally { loading = false; }
        }
        private void Forget(object sender, RoutedEventArgs e)
        {
            if (loading || SelectedUser == null) return;
            try { File.Delete(CredentialPath()); } catch (DirectoryNotFoundException) { }
            catch (Exception ex) { MessageBox.Show("حذف رمز ذخیره‌شده ممکن نشد. " + ex.Message); }
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            var user = Database.FindUser(SelectedUser ?? "");
            if (user == null || !SecurityService.VerifyPassword(PasswordBox.Password, user.Salt, user.Hash, user.Iterations))
            {
                ErrorText.Text = "نام کاربری یا گذرواژه صحیح نیست.";
                PasswordBox.Clear();
                return;
            }
            if (Remember.IsChecked == true)
            {
                try {
                    string path = CredentialPath();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(PasswordBox.Password), Encoding.UTF8.GetBytes(SelectedUser), DataProtectionScope.CurrentUser));
                } catch (Exception ex) { MessageBox.Show("ذخیره رمز ممکن نشد. " + ex.Message); }
            }
            Session.UserId = user.Id;
            Session.Username = user.Username;
            Session.DisplayName = user.DisplayName;
            Session.Role = user.Role;
            DialogResult = true;
        }
    }
}
