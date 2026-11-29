using System;
using System.Windows;

namespace Mazandasht.Desktop.Views
{
    public partial class KeyDisplayWindow : Window
    {
        public KeyDisplayWindow(string username, string privateKey)
        {
            InitializeComponent();
            UserText.Text = "کاربر: " + username;
            KeyBox.Text = privateKey;
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            try { Clipboard.SetText(KeyBox.Text); StatusText.Text = "کلید در حافظه موقت کپی شد؛ آن را در محل امن ذخیره کنید."; }
            catch (Exception ex) { StatusText.Text = "کپی ناموفق: " + ex.Message; }
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
