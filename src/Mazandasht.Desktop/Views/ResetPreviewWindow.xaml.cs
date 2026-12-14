using System;
using System.Globalization;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class ResetPreviewWindow : WorkspaceForm
    {
        private readonly ResetPreview _preview;
        public ResetPreviewWindow()
        {
            InitializeComponent();
            if (!Session.IsAdministrator) { MessageBox.Show("فقط مدیر اصلی مجاز است."); IsEnabled = false; return; }
            _preview = ResetService.GetPreview();
            var c = CultureInfo.GetCultureInfo("fa-IR");
            DocumentsCountText.Text = "اسناد: " + _preview.Documents.ToString("N0", c);
            WeighCountText.Text = "قبض باسکول: " + _preview.WeighTickets.ToString("N0", c);
            PartiesCountText.Text = "طرف حساب: " + _preview.Parties.ToString("N0", c);
            ProductsCountText.Text = "محصول: " + _preview.Products.ToString("N0", c);
            GroupsCountText.Text = "گروه محصول: " + _preview.ProductGroups.ToString("N0", c);
            BanksCountText.Text = "بانک: " + _preview.Banks.ToString("N0", c);
            OperationsCountText.Text = "نوع عملیات: " + _preview.OperationTypes.ToString("N0", c);
            UsersCountText.Text = "کاربر: " + _preview.Users.ToString("N0", c);
            UpdatePhrase();
        }

        private bool IsFactory { get { return FactoryRadio != null && FactoryRadio.IsChecked == true; } }
        private void Mode_Checked(object sender, RoutedEventArgs e) { UpdatePhrase(); }
        private void UpdatePhrase() { if (PhraseText != null) PhraseText.Text = ResetService.RequiredPhrase(IsFactory); }

        private void Execute_Click(object sender, RoutedEventArgs e)
        {
            string mode = IsFactory ? "Factory Reset" : "پاکسازی داده‌های عملیاتی";
            if (MessageBox.Show("عملیات «" + mode + "» پس از Backup اجرا می‌شود. ادامه می‌دهید؟",
                "تأیید نهایی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var backup = ResetService.Execute(IsFactory, ConfirmationBox.Text, _preview);
                StatusText.Text = "پاکسازی انجام شد. Backup قبل از عملیات: " + backup.FilePath + " | SHA-256: " + backup.Sha256;
                Complete();
            }
            catch (Exception ex) { StatusText.Text = "پاکسازی انجام نشد: " + ex.Message; }
        }
    }
}
