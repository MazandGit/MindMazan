using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class PurchaseInvoiceWindow : DeskPage
    {
        private readonly ObservableCollection<SelectableTicketRow> _sourceRows = new ObservableCollection<SelectableTicketRow>();
        private readonly ObservableCollection<PurchaseLineEditorRow> _lineRows = new ObservableCollection<PurchaseLineEditorRow>();
        private int _invoiceDocumentId;
        private string _invoiceNo;
        private int _partyId;
        private bool _submitted;
        private bool _approved;

        public PurchaseInvoiceWindow()
        {
            InitializeComponent();
            PartyBox.ItemsSource = Database.GetParties().Where(x => x.Status == "فعال").ToList();
            InvoiceDateBox.SelectedDate = DateTime.Today;
            DiscountModeBox.SelectedIndex = 0;
            VatModeBox.SelectedIndex = 0;
            SourceGrid.ItemsSource = _sourceRows;
            LinesGrid.ItemsSource = _lineRows;
            bool manager = Session.IsAdministrator || Session.Role == "MANAGER";
            ApproveButton.Visibility = manager ? Visibility.Visible : Visibility.Collapsed;
            ApproveReceiptButton.Visibility = manager ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PartyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_invoiceDocumentId == 0)
            {
                ClearSources();
                _lineRows.Clear();
                LineCountText.Text = "۰ ردیف";
                RecalculatePreview();
            }
        }

        private void AddParty_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PartyQuickAddWindow { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                PartyBox.ItemsSource = Database.GetParties().Where(x => x.Status == "فعال").ToList();
                foreach (PartyRow row in PartyBox.Items)
                    if (row.Code == dialog.CreatedCode) { PartyBox.SelectedValue = row.Id; break; }
            }
        }

        private void LoadSources_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("ابتدا تأمین‌کننده را انتخاب کنید.");
                _partyId = Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture);
                ClearSources();
                foreach (var ticket in InvoiceService.GetAvailablePurchaseWeighTickets(_partyId))
                    _sourceRows.Add(new SelectableTicketRow(ticket));
                SourceCountText.Text = _sourceRows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " قبض تأییدشده";
                CalculationErrorText.Text = "";
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void ClearSources()
        {
            _sourceRows.Clear();
            SourceCountText.Text = "۰ قبض";
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _sourceRows) row.IsSelected = true;
        }

        private void ClearSelection_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _sourceRows) row.IsSelected = false;
        }

        private void AddSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceDocumentId != 0) return;
            var selected = _sourceRows.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0) { CalculationErrorText.Text = "حداقل یک قبض را انتخاب کنید."; return; }
            foreach (var row in selected)
            {
                if (_lineRows.Any(x => x.WeighTicketDocumentId == row.Ticket.DocumentId)) continue;
                _lineRows.Add(new PurchaseLineEditorRow(row.Ticket));
            }
            LineCountText.Text = _lineRows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ردیف";
            RecalculatePreview();
        }

        private void RemoveLine_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceDocumentId != 0) return;
            var row = LinesGrid.SelectedItem as PurchaseLineEditorRow;
            if (row == null) return;
            _lineRows.Remove(row);
            LineCountText.Text = _lineRows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ردیف";
            RecalculatePreview();
        }

        private void LinesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(RecalculatePreview), DispatcherPriority.Background);
        }

        private void Calculate_Click(object sender, RoutedEventArgs e) { RecalculatePreview(); }

        private void RecalculatePreview()
        {
            try
            {
                var result = PurchaseInvoiceDetailedMath.Calculate(BuildMathInput());
                WeightSummaryText.Text = "وزن مرجع " + F(result.SourceNetWeightKg) + " kg  |  افت " + F(result.PercentageLossKg)
                    + " kg  |  ضایعات " + F(result.WasteKg) + " kg  |  قابل پرداخت " + F(result.PayableWeightKg) + " kg";
                BaseAmountText.Text = "جمع پایه: " + F(result.BaseAmountRial) + " ریال";
                DiscountText.Text = "تخفیف: " + F(result.DiscountRial) + " ریال";
                VatText.Text = "مالیات بر ارزش افزوده: " + F(result.VatRial) + " ریال";
                CostsText.Text = "کرایه " + F(result.FreightRial) + "  |  کمیسیون " + F(result.CommissionRial)
                    + "  |  سایر " + F(result.AdditionalCostsRial) + " ریال";
                FinalAmountText.Text = "مبلغ نهایی: " + F(result.FinalAmountRial) + " ریال";
                CalculationErrorText.Text = result.AgreementDifferenceRial == 0 ? "" :
                    "اختلاف مبلغ توافقی با محاسبه سیستم: " + F(result.AgreementDifferenceRial) + " ریال؛ نیازمند علت و تأیید مدیر.";
            }
            catch (Exception ex)
            {
                WeightSummaryText.Text = "وزن و مبلغ تا تکمیل ورودی‌ها محاسبه نشده است.";
                BaseAmountText.Text = "جمع پایه: —";
                DiscountText.Text = "تخفیف: —";
                VatText.Text = "مالیات: —";
                CostsText.Text = "هزینه‌ها: —";
                FinalAmountText.Text = "مبلغ نهایی: —";
                CalculationErrorText.Text = ex.Message;
            }
        }

        private PurchaseInvoiceDetailedInput BuildMathInput()
        {
            var input = new PurchaseInvoiceDetailedInput
            {
                Lines = _lineRows.Select(x => new PurchaseInvoiceDetailedLineInput
                {
                    SourceNetWeightKg = x.SourceNetWeightKg,
                    LossPercent = ParseDecimal(x.LossPercentText, "درصد افت"),
                    WasteKg = ParseDecimal(x.WasteKgText, "ضایعات kg"),
                    PurchaseRateRialPerKg = ParseDecimal(x.PurchaseRateText, "فی خرید")
                }).ToList(),
                Discount = ReadAdjustment(DiscountModeBox, DiscountValueBox, "تخفیف"),
                ValueAddedTax = ReadAdjustment(VatModeBox, VatValueBox, "مالیات"),
                FreightRial = ParseLong(FreightBox.Text, "کرایه"),
                CommissionRial = ParseLong(CommissionBox.Text, "کمیسیون"),
                AdditionalCostsRial = ParseLong(AdditionalCostsBox.Text, "هزینه‌های دیگر"),
                AgreedFinalRial = string.IsNullOrWhiteSpace(AgreedFinalBox.Text) ? (long?)null : ParseLong(AgreedFinalBox.Text, "مبلغ توافقی")
            };
            var vatMode = SelectedMode(VatModeBox);
            if (input.ValueAddedTax != null && vatMode == InvoiceAdjustmentMode.Percentage)
                input.VatTaxableBaseRial = ParseLong(VatBaseBox.Text, "مبنای مالیات");
            return input;
        }

        private static InvoiceAdjustmentInput ReadAdjustment(ComboBox modeBox, TextBox valueBox, string field)
        {
            if (string.IsNullOrWhiteSpace(valueBox.Text)) return null;
            decimal value = ParseDecimal(valueBox.Text, field);
            if (value == 0m) return null;
            var mode = SelectedMode(modeBox);
            if (mode == InvoiceAdjustmentMode.FixedRial)
                return new InvoiceAdjustmentInput { Mode = mode, FixedAmountRial = MoneyMath.RoundFinalRial(value) };
            return new InvoiceAdjustmentInput { Mode = mode, Percent = value };
        }

        private static InvoiceAdjustmentMode SelectedMode(ComboBox box)
        {
            var item = box.SelectedItem as ComboBoxItem;
            if (item == null) throw new InvalidOperationException("نوع تخفیف/مالیات را انتخاب کنید.");
            InvoiceAdjustmentMode mode;
            if (!Enum.TryParse(Convert.ToString(item.Tag, CultureInfo.InvariantCulture), true, out mode))
                throw new InvalidOperationException("نوع محاسبه تخفیف/مالیات معتبر نیست.");
            return mode;
        }

        private void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_invoiceDocumentId != 0) throw new InvalidOperationException("این فاکتور قبلاً ذخیره شده است.");
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("تأمین‌کننده را انتخاب کنید.");
                if (_lineRows.Count == 0) throw new InvalidOperationException("هیچ قبضی به فاکتور اضافه نشده است.");
                var math = BuildMathInput();
                _partyId = Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture);
                var command = new PurchaseInvoiceDraftCommand
                {
                    PartyId = _partyId,
                    InvoiceDate = InvoiceDateBox.SelectedDate ?? DateTime.Today,
                    Lines = _lineRows.Select(x => new PurchaseInvoiceDraftLineCommand
                    {
                        WeighTicketDocumentId = x.WeighTicketDocumentId,
                        LossPercent = ParseDecimal(x.LossPercentText, "درصد افت"),
                        WasteKg = ParseDecimal(x.WasteKgText, "ضایعات kg"),
                        PurchaseRateRialPerKg = ParseDecimal(x.PurchaseRateText, "فی خرید")
                    }).ToList(),
                    Discount = math.Discount, ValueAddedTax = math.ValueAddedTax,
                    VatTaxableBaseRial = math.VatTaxableBaseRial,
                    FreightRial = math.FreightRial, CommissionRial = math.CommissionRial,
                    AdditionalCostsRial = math.AdditionalCostsRial, AgreedFinalRial = math.AgreedFinalRial,
                    AgreementReason = AgreementReasonBox.Text,
                    Notes = "فاکتور خرید از قبض‌های باسکول انتخاب‌شده"
                };
                var created = InvoiceService.CreatePurchaseDraft(command);
                _invoiceDocumentId = created.DocumentId;
                _invoiceNo = created.InvoiceNo;
                StatusText.Text = "پیش‌نویس ذخیره شد: " + _invoiceNo;
                LockInvoiceFields();
                SubmitButton.IsEnabled = true;
                AddPaymentButton.IsEnabled = true;
                PartyAccountButton.IsEnabled = true;
                UpdatePaymentSummary();
                CalculationErrorText.Text = "پیش‌نویس ذخیره شد؛ اکنون می‌توانید چند پرداخت را ثبت کنید. تأیید رسیدها پس از تأیید فاکتور امکان‌پذیر است.";
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void Submit_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceDocumentId <= 0) return;
            try
            {
                if (_invoiceDocumentId <= 0) throw new InvalidOperationException("ابتدا پیش‌نویس را ذخیره کنید.");
                InvoiceService.SubmitPurchaseDraft(_invoiceDocumentId);
                _submitted = true;
                StatusText.Text = "در انتظار تأیید مدیر • " + _invoiceNo;
                SubmitButton.IsEnabled = false;
                AddPaymentButton.IsEnabled = true;
                if (ApproveButton.Visibility == Visibility.Visible) ApproveButton.IsEnabled = true;
                UpdatePaymentSummary();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void Approve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_submitted) throw new InvalidOperationException("فاکتور هنوز به صف بررسی ارسال نشده است.");
                InvoiceService.ApprovePurchaseInvoice(_invoiceDocumentId);
                _approved = true;
                StatusText.Text = "تأیید مدیر شد • " + _invoiceNo + " • بدون Posting دفتر کل/انبار";
                ApproveButton.IsEnabled = false;
                UpdatePaymentSummary();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void AddPayment_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceDocumentId <= 0) return;
            try
            {
                _approved = InvoiceService.IsInvoiceApproved(_invoiceDocumentId, "PURCHASE");
                var balance = PaymentReceiptService.GetInvoiceBalance(_invoiceDocumentId);
                long allocatable = Math.Max(0L, balance.OutstandingRial - balance.PendingReceiptRial);
                var dialog = new PaymentReceiptWindow(_partyId, _invoiceDocumentId, _invoiceNo, allocatable) { Owner = Window.GetWindow(this) };
                if (dialog.ShowDialog() == true)
                {
                    CalculationErrorText.Text = "رسید " + dialog.CreatedReceiptNo + " ثبت شد؛ تأیید نهایی آن پس از تأیید فاکتور امکان‌پذیر است.";
                    UpdatePaymentSummary();
                }
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void UpdatePaymentSummary()
        {
            if (_invoiceDocumentId <= 0) return;
            try
            {
                var balance = PaymentReceiptService.GetInvoiceBalance(_invoiceDocumentId);
                PaymentRowsGrid.ItemsSource = PaymentReceiptService.GetInvoiceReceipts(_invoiceDocumentId);
                BalanceText.Text = "مبلغ فاکتور " + F(balance.InvoiceAmountRial) + " | پرداخت تأییدشده " + F(balance.ApprovedPaidRial)
                    + " | در انتظار تأیید " + F(balance.PendingReceiptRial) + " | مانده " + F(balance.OutstandingRial)
                    + " ریال | چک تحویلیِ در انتظار پاس " + F(balance.AcceptedChequePendingClearanceRial);
                if (balance.IsFullySettled) BalanceText.Text += " • تسویه فاکتور کامل";

                var account = PartyAccountService.GetSummary(_partyId);
                var accountLabel = account.BalanceRial > 0 ? "بدهی به شخص" :
                    account.BalanceRial < 0 ? "اعتبار/پیش‌پرداخت شخص" :
                    account.PendingReceiptsRial > 0 || account.PendingInvoicesRial > 0 ? "مانده قطعی صفر؛ سند در انتظار تأیید" :
                    account.ChequesPendingClearanceRial > 0 ? "تسویه اسنادی؛ چک در انتظار وصول" : "حساب تسویه است";
                PartyAccountText.Text = "مانده حساب تأییدشده: " + accountLabel + " "
                    + F(Math.Abs(account.BalanceRial)) + " ریال | فاکتورهای در انتظار تأیید: "
                    + F(account.PendingInvoicesRial) + " | رسیدهای در انتظار تأیید: "
                    + F(account.PendingReceiptsRial) + " | چک‌های وصول‌نشده: "
                    + F(account.ChequesPendingClearanceRial) + " ریال";

                AddPaymentButton.IsEnabled = balance.OutstandingRial > balance.PendingReceiptRial;
                PartyAccountButton.IsEnabled = _partyId > 0;
                ApproveReceiptButton.IsEnabled = _approved && balance.PendingReceiptRial > 0;
                PrintSettlementButton.IsEnabled = _approved && balance.IsFullySettled;
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void RefreshPayments_Click(object sender, RoutedEventArgs e)
        {
            UpdatePaymentSummary();
        }

        private void PrintSettlement_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_approved || _invoiceDocumentId <= 0)
                    throw new InvalidOperationException("ابتدا فاکتور را تأیید و تسویه کامل آن را ثبت کنید.");
                var snapshot = SettlementReceiptService.CreateOrLoadFullReceipt(_invoiceDocumentId, "PURCHASE");
                var window = new SettlementReceiptWindow(snapshot) { Owner = Window.GetWindow(this) };
                window.ShowDialog();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void PartyAccount_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_partyId <= 0) throw new InvalidOperationException("طرف‌حساب فاکتور مشخص نیست.");
                var window = new PartyAccountWindow(_partyId) { Owner = Window.GetWindow(this) };
                window.ShowDialog();
                UpdatePaymentSummary();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }


        private void ApproveReceipt_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var row = PaymentRowsGrid.SelectedItem as InvoicePaymentRow;
                if (row == null) throw new InvalidOperationException("یک رسید را انتخاب کنید.");
                PaymentReceiptService.Approve(row.DocumentId);
                UpdatePaymentSummary();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void LockInvoiceFields()
        {
            PartyBox.IsEnabled = false;
            InvoiceDateBox.IsEnabled = false;
            SourceGrid.IsEnabled = false;
            LinesGrid.IsReadOnly = true;
            DiscountModeBox.IsEnabled = false;
            DiscountValueBox.IsEnabled = false;
            VatModeBox.IsEnabled = false;
            VatValueBox.IsEnabled = false;
            VatBaseBox.IsEnabled = false;
            FreightBox.IsEnabled = false;
            CommissionBox.IsEnabled = false;
            AdditionalCostsBox.IsEnabled = false;
            AgreedFinalBox.IsEnabled = false;
            AgreementReasonBox.IsEnabled = false;
            SaveDraftButton.IsEnabled = false;
            CalculateButton.IsEnabled = false;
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

        private static decimal ParseDecimal(string value, string field)
        {
            decimal result;
            if (!decimal.TryParse(NormalizeDigits(value), NumberStyles.Number, CultureInfo.InvariantCulture, out result))
                throw new ArgumentException(field + " باید عدد معتبر باشد.");
            return result;
        }

        private static long ParseLong(string value, string field)
        {
            decimal result = ParseDecimal(value, field);
            if (result < 0m || result != decimal.Truncate(result))
                throw new ArgumentException(field + " باید عدد صحیح نامنفی ریال باشد.");
            return decimal.ToInt64(result);
        }

        private static string F(decimal value) { return value.ToString("N3", CultureInfo.GetCultureInfo("fa-IR")); }
        private static string F(long value) { return value.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")); }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }

        private sealed class SelectableTicketRow : INotifyPropertyChanged
        {
            private bool _isSelected;
            public InvoiceWeighTicketRow Ticket { get; private set; }
            public bool IsSelected
            {
                get { return _isSelected; }
                set { if (_isSelected == value) return; _isSelected = value; OnPropertyChanged("IsSelected"); }
            }
            public SelectableTicketRow(InvoiceWeighTicketRow ticket) { Ticket = ticket; }
            public event PropertyChangedEventHandler PropertyChanged;
            private void OnPropertyChanged(string name)
            {
                var handler = PropertyChanged;
                if (handler != null) handler(this, new PropertyChangedEventArgs(name));
            }
        }

        private sealed class PurchaseLineEditorRow : INotifyPropertyChanged
        {
            private string _lossPercentText = "0";
            private string _wasteKgText = "0";
            private string _purchaseRateText = "0";
            public int WeighTicketDocumentId { get; private set; }
            public string TicketNo { get; private set; }
            public string ProductName { get; private set; }
            public decimal SourceNetWeightKg { get; private set; }
            public string LossPercentText { get { return _lossPercentText; } set { _lossPercentText = value; OnChanged(); } }
            public string WasteKgText { get { return _wasteKgText; } set { _wasteKgText = value; OnChanged(); } }
            public string PurchaseRateText { get { return _purchaseRateText; } set { _purchaseRateText = value; OnChanged(); } }
            public decimal PercentageLossKg { get { decimal v; return decimal.TryParse(PurchaseInvoiceWindow.NormalizeDigits(_lossPercentText), NumberStyles.Number, CultureInfo.InvariantCulture, out v) ? SourceNetWeightKg * v / 100m : 0m; } }
            public decimal PayableWeightKg { get { decimal loss, waste; decimal.TryParse(PurchaseInvoiceWindow.NormalizeDigits(_lossPercentText), NumberStyles.Number, CultureInfo.InvariantCulture, out loss); decimal.TryParse(PurchaseInvoiceWindow.NormalizeDigits(_wasteKgText), NumberStyles.Number, CultureInfo.InvariantCulture, out waste); return SourceNetWeightKg - (SourceNetWeightKg * loss / 100m) - waste; } }
            public decimal RawAmountRial { get { decimal rate; decimal.TryParse(PurchaseInvoiceWindow.NormalizeDigits(_purchaseRateText), NumberStyles.Number, CultureInfo.InvariantCulture, out rate); return Math.Max(0m, PayableWeightKg * rate); } }
            public PurchaseLineEditorRow(InvoiceWeighTicketRow ticket)
            {
                WeighTicketDocumentId = ticket.DocumentId;
                TicketNo = ticket.DocumentNo;
                ProductName = ticket.ProductName;
                SourceNetWeightKg = ticket.NetKg;
            }
            public event PropertyChangedEventHandler PropertyChanged;
            private void OnChanged()
            {
                var handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this, new PropertyChangedEventArgs("LossPercentText"));
                    handler(this, new PropertyChangedEventArgs("WasteKgText"));
                    handler(this, new PropertyChangedEventArgs("PurchaseRateText"));
                    handler(this, new PropertyChangedEventArgs("PercentageLossKg"));
                    handler(this, new PropertyChangedEventArgs("PayableWeightKg"));
                    handler(this, new PropertyChangedEventArgs("RawAmountRial"));
                }
            }
        }
    }
}