using System;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class CreateUserWindow : Window
    {
        public NewUserResult CreatedUser { get; private set; }
        public CreateUserWindow() { InitializeComponent(); RoleBox.SelectedIndex = 1; }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PasswordBox.Password != ConfirmBox.Password) throw new ArgumentException("تکرار گذرواژه یکسان نیست.");
                var role = RoleBox.SelectedItem as ComboBoxItem;
                if (role == null) throw new ArgumentException("نقش را انتخاب کنید.");
                CreatedUser = UserService.CreateUser(UsernameBox.Text, DisplayNameBox.Text, Convert.ToString(role.Tag), PasswordBox.Password);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
