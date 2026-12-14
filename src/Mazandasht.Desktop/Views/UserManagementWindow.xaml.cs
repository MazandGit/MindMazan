using System;
using System.Windows;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class UserManagementWindow : WorkspaceForm
    {
        public UserManagementWindow()
        {
            InitializeComponent();
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی به مدیریت کاربران دسترسی دارد."); IsEnabled = false; return; }
            LoadUsers();
        }

        private void LoadUsers() { UsersGrid.ItemsSource = UserService.GetUsers(); }
        private void Refresh_Click(object sender, RoutedEventArgs e) { LoadUsers(); }

        private void NewUser_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new CreateUserWindow();
            OpenRelated("کاربر جدید", dialog, () =>
            {
                LoadUsers();
                var key = new KeyDisplayWindow(dialog.CreatedUser.Username, dialog.CreatedUser.PrivateKey) { Owner = Window.GetWindow(this) };
                key.ShowDialog();
            });
        }

        private void Rotate_Click(object sender, RoutedEventArgs e)
        {
            var row = UsersGrid.SelectedItem as UserRow;
            if (row == null) { MessageBox.Show("ابتدا یک کاربر انتخاب کنید."); return; }
            if (row.Id == Session.UserId && MessageBox.Show("در حال چرخش کلید کاربر فعلی هستید. کلید جدید را بلافاصله ذخیره کنید. ادامه؟",
                "تأیید", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var result = UserService.RotatePrivateKey(row.Id);
                LoadUsers();
                var key = new KeyDisplayWindow(result.Username, result.PrivateKey) { Owner = Window.GetWindow(this) };
                key.ShowDialog();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
