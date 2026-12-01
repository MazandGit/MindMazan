using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class PaymentReceiptWindow : Window
    {
        private readonly int _partyId;
        private readonly int _invoiceDocumentId;
        private readonly long _outstandingRial;
        private List<PaymentReceiptInvoiceOption> _invoiceOptions;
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
            LoadInvoiceOptions();
            UpdateAllocationSummary();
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

        private void LoadInvoiceOptions()
        {
            _invoiceOptions = PaymentReceiptService.GetPartyInvoices(_partyId, "OUTGOING");
            var defaultOption = _invoiceOptions.FirstOrDefault(x => x.InvoiceDocumentId == _invoiceDocumentId);
            if (defaultOption != null)
                defaultOption.AllocationRialText = Math.Min(_outstandingRial, defaultOption.AllocatableRial).ToString(CultureInfo.InvariantCulture);
            AllocationsGrid.ItemsSource = _invoiceOptions;
        }

        private long ParseWholeRial(string value, string fieldName)
        {
            long parsed;
            if (!long.TryParse(NormalizeDigits(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) || parsed < 0)
                throw new ArgumentException(fieldName + " باید عدد صحیح نامنفی ریال باشد.");
            return parsed;
        }

        private long GetReceiptAmount()
        {
            long amount;
            if (!long.TryParse(NormalizeDigits(AmountBox.Text), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) || amount <= 0)
                throw new ArgumentException("مبلغ پرداخت باید عدد صحیح مثبت ریال باشد.");
            return amount;
        }

        private void CommitAllocationEdit()
        {
            AllocationsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            AllocationsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }

        private void UpdateAllocationSummary()
        {
            if (AllocationSummaryText == null || AmountBox == null) return;
            try
            {
                long receiptAmount = GetReceiptAmount();
                long allocated = 0;
                if (_invoiceOptions != null)
                    foreach (var option in _invoiceOptions)
                        allocated = checked(allocated + ParseWholeRial(option.AllocationRialText, "مبلغ تخصیص"));
                long unallocated = receiptAmount - allocated;
                AllocationSummaryText.Text = "جمع تخصیص: " + allocated.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"))
                    + " ریال  •  اعتبار تخصیص‌نیافته: " + unallocated.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال";
                AllocationSummaryText.Foreground = unallocated < 0 ? System.Windows.Media.Brushes.OrangeRed : System.Windows.Media.Brushes.LightGreen;
            }
            catch (Exception ex)
            {
                AllocationSummaryText.Text = ex.Message;
                AllocationSummaryText.Foreground = System.Windows.Media.Brushes.OrangeRed;
            }
        }

        private void AmountBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (AllocationSummaryText != null) UpdateAllocationSummary();
        }

        private void AutoAllocate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                CommitAllocationEdit();
                long remaining = GetReceiptAmount();
                foreach (var option in _invoiceOptions)
                {
                    long allocated = 0;
                    if (string.Equals(option.Status, "APPROVED", StringComparison.OrdinalIgnoreCase))
                    {
                        allocated = Math.Min(remaining, option.AllocatableRial);
                        remaining -= allocated;
                    }
                    option.AllocationRialText = allocated.ToString(CultureInfo.InvariantCulture);
                }
                AllocationsGrid.Items.Refresh();
                UpdateAllocationSummary();
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }

        private void ClearAllocations_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceOptions != null)
                foreach (var option in _invoiceOptions) option.AllocationRialText = "0";
            AllocationsGrid.Items.Refresh();
            UpdateAllocationSummary();
        }

        private void AllocationsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateAllocationSummary), DispatcherPriority.Background);
        }

        private IList<PaymentReceiptAllocationInput> BuildAllocations(long receiptAmount)
        {
            var allocations = new List<PaymentReceiptAllocationInput>();
            long total = 0;
            if (_invoiceOptions == null) return allocations;
            foreach (var option in _invoiceOptions)
            {
                long value = ParseWholeRial(option.AllocationRialText, "مبلغ تخصیص");
                if (value == 0) continue;
                if (value > option.AllocatableRial)
                    throw new InvalidOperationException("تخصیص فاکتور " + option.InvoiceNo + " از مانده قابل تخصیص بیشتر است.");
                total = checked(total + value);
                allocations.Add(new PaymentReceiptAllocationInput
                {
                    InvoiceDocumentId = option.InvoiceDocumentId,
                    AllocatedAmountRial = value
                });
            }
            if (total > receiptAmount)
                throw new InvalidOperationException("جمع تخصیص‌ها از مبلغ رسید بیشتر است.");
            return allocations;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var methodItem = MethodBox.SelectedItem as ComboBoxItem;
                if (methodItem == null) throw new InvalidOperationException("روش پرداخت را انتخاب کنید.");
                long amount = GetReceiptAmount();
                CommitAllocationEdit();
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
                    Allocations = BuildAllocations(amount)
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