using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class LoginWindow : Window
    {
        public LoginWindow() { InitializeComponent(); UsernameBox.Focus(); }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            var user = Database.FindUser(UsernameBox.Text);
            if (user == null || !SecurityService.VerifyPassword(PasswordBox.Password, user.Salt, user.Hash, user.Iterations))
            {
                ErrorText.Text = "نام کاربری یا گذرواژه صحیح نیست.";
                PasswordBox.Clear();
                return;
            }
            Session.UserId = user.Id;
            Session.Username = user.Username;
            Session.DisplayName = user.DisplayName;
            Session.Role = user.Role;
            DialogResult = true;
        }
    }
}
