using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class PaymentReceiptWindow : Window
    {
        private readonly int _partyId;
        private readonly int _invoiceDocumentId;
        private readonly long _outstandingRial;
        public string CreatedReceiptNo { get; private set; }

        public PaymentReceiptWindow(int partyId, int invoiceDocumentId, string invoiceNo, long suggestedAmountRial)
        {
            _partyId = partyId;
            _invoiceDocumentId = invoiceDocumentId;
            _outstandingRial = Math.Max(0L, suggestedAmountRial);
            InitializeComponent();
            InvoiceText.Text = "فاکتور " + invoiceNo + " • ثبت پرداخت به طرف حساب";
            BalanceText.Text = "مبلغ پیشنهادی بر اساس مانده: " + suggestedAmountRial.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال";
            AmountBox.Text = suggestedAmountRial.ToString(CultureInfo.InvariantCulture);
            PaymentDateBox.SelectedDate = DateTime.Today;
            IssueDateBox.SelectedDate = DateTime.Today;
            DueDateBox.SelectedDate = DateTime.Today.AddDays(30);
            MethodBox.SelectedIndex = 0;
            ChequeBankBox.ItemsSource = Database.GetBanks();
            if (ChequeBankBox.Items.Count > 0) ChequeBankBox.SelectedIndex = 0;
            RefreshBankAccounts();
        }

        private void RefreshBankAccounts()
        {
            BankAccountBox.ItemsSource = PaymentReceiptService.GetActiveBankAccounts();
            if (BankAccountBox.Items.Count > 0) BankAccountBox.SelectedIndex = 0;
        }

        private void MethodBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MethodBox == null || BankTransferPanel == null || ChequePanel == null) return;
            var item = MethodBox.SelectedItem as ComboBoxItem;
            string method = item == null ? "CASH" : Convert.ToString(item.Tag, CultureInfo.InvariantCulture);
            BankTransferPanel.Visibility = method == "BANK_TRANSFER" ? Visibility.Visible : Visibility.Collapsed;
            ChequePanel.Visibility = method == "ISSUED_CHEQUE" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AddBankAccount_Click(object sender, RoutedEventArgs e)
        {
            if (!(Session.IsAdministrator || string.Equals(Session.Role, "MANAGER", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("تعریف حساب بانکی فقط برای مدیر مجاز است.");
                return;
            }
            var dialog = new BankAccountQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true) RefreshBankAccounts();
        }

        private static string NormalizeDigits(string value)
        {
            if (value == null) return "";
            const string fa = "۰۱۲۳۴۵۶۷۸۹";
            const string ar = "٠١٢٣٤٥٦٧٨٩";
            for (int i = 0; i < 10; i++)
            {
                value = value.Replace(fa[i], (char)('0' + i));
                value = value.Replace(ar[i], (char)('0' + i));
            }
            return value.Replace("٬", "").Replace(",", "").Trim();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var methodItem = MethodBox.SelectedItem as ComboBoxItem;
                if (methodItem == null) throw new InvalidOperationException("روش پرداخت را انتخاب کنید.");
                long amount;
                if (!long.TryParse(NormalizeDigits(AmountBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) || amount <= 0)
                    throw new ArgumentException("مبلغ پرداخت باید عدد صحیح مثبت ریال باشد.");
                string method = Convert.ToString(methodItem.Tag, CultureInfo.InvariantCulture);
                var command = new PaymentReceiptDraftCommand
                {
                    PartyId = _partyId,
                    Direction = "OUTGOING",
                    PaymentMethod = method,
                    AmountRial = amount,
                    PaymentDate = PaymentDateBox.SelectedDate ?? DateTime.Today,
                    Reference = ReferenceBox.Text,
                    Notes = NotesBox.Text,
                    Allocations = _outstandingRial > 0
                        ? new[] { new PaymentReceiptAllocationInput { InvoiceDocumentId = _invoiceDocumentId, AllocatedAmountRial = Math.Min(amount, _outstandingRial) } }
                        : new PaymentReceiptAllocationInput[0]
                };
                if (method == "BANK_TRANSFER")
                {
                    if (BankAccountBox.SelectedValue == null) throw new InvalidOperationException("ابتدا حساب بانکی را در تنظیمات تعریف کنید.");
                    command.BankAccountId = Convert.ToInt32(BankAccountBox.SelectedValue, CultureInfo.InvariantCulture);
                }
                if (method == "ISSUED_CHEQUE")
                {
                    if (ChequeBankBox.SelectedValue == null) throw new InvalidOperationException("بانک چک را انتخاب کنید.");
                    command.Cheque = new ChequeDraftInput
                    {
                        ChequeNumber = ChequeNumberBox.Text,
                        SayadId = SayadBox.Text,
                        BankId = Convert.ToInt32(ChequeBankBox.SelectedValue, CultureInfo.InvariantCulture),
                        Branch = BranchBox.Text,
                        IssueDate = IssueDateBox.SelectedDate ?? DateTime.Today,
                        DueDate = DueDateBox.SelectedDate ?? DateTime.Today.AddDays(30)
                    };
                }

                var created = PaymentReceiptService.CreateDraft(command);
                PaymentReceiptService.SubmitDraft(created.DocumentId);
                CreatedReceiptNo = created.ReceiptNo;
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}