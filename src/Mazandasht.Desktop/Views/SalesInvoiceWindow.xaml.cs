using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Core.Domain;
using Mazandasht.Desktop.Models;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class SalesInvoiceWindow : DeskPage
    {
        private readonly ObservableCollection<SalesLineEditorRow> _lineRows = new ObservableCollection<SalesLineEditorRow>();
        private InvoiceWeighTicketRow _sourceTicket;
        private int _invoiceDocumentId;
        private string _invoiceNo;
        private int _partyId;
        private bool _submitted;
        private bool _approved;

        public SalesInvoiceWindow()
        {
            InitializeComponent();
            PartyBox.ItemsSource = Database.GetParties().Where(x => x.Status == "فعال").ToList();
            ProductBox.ItemsSource = MasterDataService.GetProducts();
            InvoiceDateBox.SelectedDate = DateTime.Today;
            CommissionModeBox.SelectedIndex = 0;
            LinesGrid.ItemsSource = _lineRows;
            bool manager = Session.IsAdministrator || Session.Role == "MANAGER";
            ApproveButton.Visibility = manager ? Visibility.Visible : Visibility.Collapsed;
            ApproveReceiptButton.Visibility = manager ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PartyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_invoiceDocumentId == 0)
            {
                _sourceTicket = null;
                SourceGrid.ItemsSource = null;
                _lineRows.Clear();
                LineCountText.Text = "۰ ردیف";
                SelectedSourceText.Text = "هنوز خروجی انتخاب نشده است.";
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
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("بارفروش را انتخاب کنید.");
                _partyId = Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture);
                var rows = InvoiceService.GetAvailableSalesOutboundWeighTickets(_partyId);
                _sourceTicket = null;
                _lineRows.Clear();
                LineCountText.Text = "۰ ردیف";
                SourceGrid.ItemsSource = rows;
                SourceCountText.Text = rows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " خروجی فاکتورنشده";
                _sourceTicket = null;
                SelectedSourceText.Text = "فقط یک خروجی باسکول می‌تواند به این فاکتور متصل شود.";
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void SelectOutbound_Click(object sender, RoutedEventArgs e)
        {
            var selected = SourceGrid.SelectedItem as InvoiceWeighTicketRow;
            if (selected == null) { CalculationErrorText.Text = "یک خروجی باسکول را انتخاب کنید."; return; }
            if (_sourceTicket != null && _sourceTicket.DocumentId != selected.DocumentId && _lineRows.Count > 0)
            {
                if (MessageBox.Show("با تغییر خروجی، ریزمحصولات فعلی حذف می‌شوند. ادامه می‌دهید؟",
                    "تغییر خروجی مرجع", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                _lineRows.Clear();
                LineCountText.Text = "۰ ردیف";
            }
            _sourceTicket = selected;
            SelectedSourceText.Text = "خروجی منتخب: " + selected.DocumentNo + " • " + selected.ProductName
                + " • خالص مرجع " + F(selected.NetKg) + " kg";
            RecalculatePreview();
        }

        private void AddLine_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_invoiceDocumentId != 0) return;
                if (_sourceTicket == null) throw new InvalidOperationException("ابتدا یک خروجی باسکول را انتخاب و تأیید کنید.");
                if (ProductBox.SelectedValue == null) throw new InvalidOperationException("ریز محصول را انتخاب کنید.");
                int productId = Convert.ToInt32(ProductBox.SelectedValue, CultureInfo.InvariantCulture);
                var product = ProductBox.SelectedItem as CatalogRow;
                decimal allocated = ParseDecimal(AllocatedWeightBox.Text, "وزن تخصیصی");
                decimal loss = ParseDecimal(LossPercentBox.Text, "درصد افت");
                decimal additionalLoss = ParseDecimal(AdditionalLossBox.Text, "افت اضافی");
                decimal saleRate = ParseDecimal(SaleRateBox.Text, "فی فروش");
                if (allocated <= 0m) throw new ArgumentException("وزن تخصیصی باید بیشتر از صفر باشد.");
                if (loss < 0m || loss > 100m) throw new ArgumentException("درصد افت باید بین صفر و صد باشد.");
                if (additionalLoss < 0m) throw new ArgumentException("افت اضافی نمی‌تواند منفی باشد.");
                if (saleRate <= 0m) throw new ArgumentException("فی فروش باید بیشتر از صفر باشد.");
                _lineRows.Add(new SalesLineEditorRow
                {
                    ProductId = productId, ProductName = product.Name, GradeSnapshot = GradeBox.Text,
                    AllocatedWeightKg = allocated, LossPercent = loss, AdditionalLossKg = additionalLoss,
                    SaleRateRialPerKg = saleRate
                });
                LineCountText.Text = _lineRows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ردیف";
                AllocatedWeightBox.Clear();
                LossPercentBox.Text = "0";
                AdditionalLossBox.Text = "0";
                SaleRateBox.Clear();
                GradeBox.Clear();
                RecalculatePreview();
            }
            catch (Exception ex) { CalculationErrorText.Text = ex.Message; }
        }

        private void RemoveLine_Click(object sender, RoutedEventArgs e)
        {
            if (_invoiceDocumentId != 0) return;
            var row = LinesGrid.SelectedItem as SalesLineEditorRow;
            if (row == null) return;
            _lineRows.Remove(row);
            LineCountText.Text = _lineRows.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ردیف";
            RecalculatePreview();
        }

        private void LinesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(RecalculatePreview), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void Calculate_Click(object sender, RoutedEventArgs e) { RecalculatePreview(); }

        private SalesInvoiceInput BuildMathInput()
        {
            if (_sourceTicket == null) throw new InvalidOperationException("خروجی باسکول انتخاب نشده است.");
            return new SalesInvoiceInput
            {
                SourceOutboundNetWeightKg = _sourceTicket.NetKg,
                Lines = _lineRows.Select(x => new SalesInvoiceLineInput
                {
                    AllocatedWeightKg = x.AllocatedWeightKg,
                    LossPercent = x.LossPercent,
                    AdditionalLossKg = x.AdditionalLossKg,
                    SaleRateRialPerKg = x.SaleRateRialPerKg
                }).ToList(),
                CommissionMode = SelectedMode(CommissionModeBox),
                CommissionPercent = SelectedMode(CommissionModeBox) == InvoiceAdjustmentMode.Percentage
                    ? ParseDecimal(CommissionValueBox.Text, "درصد کمیسیون") : 0m,
                CommissionFixedRial = SelectedMode(CommissionModeBox) == InvoiceAdjustmentMode.FixedRial
                    ? ParseLong(CommissionValueBox.Text, "کمیسیون") : 0L,
                FreightRial = ParseLong(FreightBox.Text, "کرایه"),
                OtherDeductionsRial = ParseLong(OtherDeductionsBox.Text, "سایر کسورات"),
                SellerDeclaredNetRial = string.IsNullOrWhiteSpace(SellerDeclaredNetBox.Text) ? (long?)null : ParseLong(SellerDeclaredNetBox.Text, "صافی اعلامی"),
                VarianceWarningThresholdRial = string.IsNullOrWhiteSpace(VarianceThresholdRialBox.Text) ? (long?)null : ParseLong(VarianceThresholdRialBox.Text, "آستانه مبلغی"),
                VarianceWarningThresholdPercent = string.IsNullOrWhiteSpace(VarianceThresholdPercentBox.Text) ? (decimal?)null : ParseDecimal(VarianceThresholdPercentBox.Text, "آستانه درصدی"),
                AgreedNetRial = string.IsNullOrWhiteSpace(AgreedNetBox.Text) ? (long?)null : ParseLong(AgreedNetBox.Text, "صافی توافقی")
            };
        }

        private void RecalculatePreview()
        {
            try
            {
                if (_lineRows.Count == 0) throw new InvalidOperationException("ابتدا ریزمحصولات را اضافه کنید.");
                var result = SalesInvoiceMath.Calculate(BuildMathInput());
                WeightSummaryText.Text = "وزن خروجی " + F(_sourceTicket.NetKg) + " kg | تخصیص " + F(result.AllocatedWeightKg)
                    + " kg | تخصیص‌نیافته " + F(result.UnallocatedWeightKg) + " kg | افت " + F(result.PercentageLossKg + result.AdditionalLossKg) + " kg";
                GrossSalesText.Text = "جمع فروش ناخالص: " + F(result.GrossSalesRial) + " ریال";
                CommissionText.Text = "کمیسیون: " + F(result.CommissionRial) + " ریال";
                CostsText.Text = "کرایه: " + F(result.FreightRial) + " | سایر کسورات: " + F(result.OtherDeductionsRial) + " ریال";
                SystemNetText.Text = "صافی سیستمی: " + F(result.SystemNetRial) + " ریال";
                VarianceText.Text = result.VarianceRial.HasValue
                    ? "صافی اعلامی: " + F(result.SellerDeclaredNetRial.Value) + " | مغایرت: " + F(result.VarianceRial.Value)
                        + " ریال (" + result.VariancePercent.Value.ToString("N3", CultureInfo.GetCultureInfo("fa-IR")) + "%)"
                    : "صافی اعلامی بارفروش هنوز وارد نشده است.";
                ReviewText.Text = result.RequiresManagerReview
                    ? "هشدار: مغایرت از آستانه مجاز عبور کرده یا آستانه‌ای تعریف نشده است؛ تأیید مدیر لازم است."
                    : result.HasVarianceWarning ? "مغایرت در محدوده آستانه است؛ علت آن را ثبت کنید." : "";
                CalculationErrorText.Text = result.UnallocatedWeightKg > 0m
                    ? "هشدار وزن: بخشی از وزن خروجی هنوز به ریزمحصولات تخصیص نیافته است؛ علت را در توضیحات ثبت کنید."
                    : "";
            }
            catch (Exception ex)
            {
                WeightSummaryText.Text = "وزن خروجی: —";
                GrossSalesText.Text = "جمع فروش ناخالص: —";
                CommissionText.Text = "کمیسیون: —";
                CostsText.Text = "هزینه‌ها: —";
                SystemNetText.Text = "صافی سیستمی: —";
                VarianceText.Text = "مغایرت: —";
                ReviewText.Text = "";
                if (_invoiceDocumentId == 0) CalculationErrorText.Text = ex.Message;
            }
        }

        private void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_invoiceDocumentId != 0) throw new InvalidOperationException("این فاکتور قبلاً ذخیره شده است.");
                if (PartyBox.SelectedValue == null) throw new InvalidOperationException("بارفروش را انتخاب کنید.");
                if (_sourceTicket == null) throw new InvalidOperationException("یک خروجی باسکول را انتخاب کنید.");
                if (_lineRows.Count == 0) throw new InvalidOperationException("حداقل یک ریزمحصول لازم است.");
                var preview = SalesInvoiceMath.Calculate(BuildMathInput());
                if (preview.UnallocatedWeightKg > 0m && string.IsNullOrWhiteSpace(VarianceReasonBox.Text))
                    throw new InvalidOperationException("وزن تخصیص‌نیافته خروجی باقی مانده است؛ علت یا توضیح آن را در قسمت علت مغایرت وارد کنید.");
                _partyId = Convert.ToInt32(PartyBox.SelectedValue, CultureInfo.InvariantCulture);
                var math = BuildMathInput();
                var command = new SalesInvoiceDraftCommand
                {
                    PartyId = _partyId,
                    OutboundWeighTicketDocumentId = _sourceTicket.DocumentId,
                    InvoiceDate = InvoiceDateBox.SelectedDate ?? DateTime.Today,
                    Lines = _lineRows.Select(x => new SalesInvoiceDraftLineCommand
                    {
                        ProductId = x.ProductId, GradeSnapshot = x.GradeSnapshot,
                        AllocatedWeightKg = x.AllocatedWeightKg, LossPercent = x.LossPercent,
                        AdditionalLossKg = x.AdditionalLossKg, SaleRateRialPerKg = x.SaleRateRialPerKg
                    }).ToList(),
                    CommissionMode = math.CommissionMode, CommissionPercent = math.CommissionPercent,
                    CommissionFixedRial = math.CommissionFixedRial, FreightRial = math.FreightRial,
                    OtherDeductionsRial = math.OtherDeductionsRial, SellerDeclaredNetRial = math.SellerDeclaredNetRial,
                    VarianceWarningThresholdRial = math.VarianceWarningThresholdRial,
                    VarianceWarningThresholdPercent = math.VarianceWarningThresholdPercent,
                    AgreedNetRial = math.AgreedNetRial, VarianceReason = VarianceReasonBox.Text,
                    Notes = "تسویه فروش بارفروش از خروجی " + _sourceTicket.DocumentNo
                };
                var created = InvoiceService.CreateSalesDraft(command);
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
                InvoiceService.SubmitSalesDraft(_invoiceDocumentId);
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
                if (!_submitted) throw new InvalidOperationException("فاکتور هنوز ارسال نشده است.");
                InvoiceService.ApproveSalesInvoice(_invoiceDocumentId);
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
                _approved = InvoiceService.IsInvoiceApproved(_invoiceDocumentId, "SALES");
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
                BalanceText.Text = "مبلغ صافی " + F(balance.InvoiceAmountRial) + " | پرداخت تأییدشده " + F(balance.ApprovedPaidRial)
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
                var snapshot = SettlementReceiptService.CreateOrLoadFullReceipt(_invoiceDocumentId, "SALES");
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
            PartyBox.IsEnabled = false; InvoiceDateBox.IsEnabled = false; SourceGrid.IsEnabled = false;
            ProductBox.IsEnabled = false; GradeBox.IsEnabled = false; AllocatedWeightBox.IsEnabled = false;
            LossPercentBox.IsEnabled = false; AdditionalLossBox.IsEnabled = false; SaleRateBox.IsEnabled = false;
            LinesGrid.IsReadOnly = true; CommissionModeBox.IsEnabled = false; CommissionValueBox.IsEnabled = false;
            FreightBox.IsEnabled = false; OtherDeductionsBox.IsEnabled = false; SellerDeclaredNetBox.IsEnabled = false;
            VarianceThresholdRialBox.IsEnabled = false; VarianceThresholdPercentBox.IsEnabled = false;
            AgreedNetBox.IsEnabled = false; VarianceReasonBox.IsEnabled = false;
            SaveDraftButton.IsEnabled = false; CalculateButton.IsEnabled = false;
        }

        private static InvoiceAdjustmentMode SelectedMode(ComboBox box)
        {
            var item = box.SelectedItem as ComboBoxItem;
            if (item == null) throw new InvalidOperationException("نوع کمیسیون را انتخاب کنید.");
            InvoiceAdjustmentMode mode;
            if (!Enum.TryParse(Convert.ToString(item.Tag, CultureInfo.InvariantCulture), true, out mode))
                throw new InvalidOperationException("نوع کمیسیون معتبر نیست.");
            return mode;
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

        private sealed class SalesLineEditorRow : INotifyPropertyChanged
        {
            private decimal _allocatedWeightKg;
            private decimal _lossPercent;
            private decimal _additionalLossKg;
            private decimal _saleRateRialPerKg;
            public int ProductId { get; set; }
            public string ProductName { get; set; }
            public string GradeSnapshot { get; set; }
            public decimal AllocatedWeightKg { get { return _allocatedWeightKg; } set { if (_allocatedWeightKg == value) return; _allocatedWeightKg = value; NotifyAll(); } }
            public decimal LossPercent { get { return _lossPercent; } set { if (_lossPercent == value) return; _lossPercent = value; NotifyAll(); } }
            public decimal AdditionalLossKg { get { return _additionalLossKg; } set { if (_additionalLossKg == value) return; _additionalLossKg = value; NotifyAll(); } }
            public decimal SaleableWeightKg { get { return AllocatedWeightKg - (AllocatedWeightKg * LossPercent / 100m) - AdditionalLossKg; } }
            public decimal PercentageLossKg { get { return AllocatedWeightKg * LossPercent / 100m; } }
            public decimal SaleRateRialPerKg { get { return _saleRateRialPerKg; } set { if (_saleRateRialPerKg == value) return; _saleRateRialPerKg = value; NotifyAll(); } }
            public decimal RawAmountRial { get { return Math.Max(0m, SaleableWeightKg * SaleRateRialPerKg); } }
            public event PropertyChangedEventHandler PropertyChanged;
            private void NotifyAll()
            {
                var handler = PropertyChanged;
                if (handler == null) return;
                handler(this, new PropertyChangedEventArgs("AllocatedWeightKg"));
                handler(this, new PropertyChangedEventArgs("LossPercent"));
                handler(this, new PropertyChangedEventArgs("AdditionalLossKg"));
                handler(this, new PropertyChangedEventArgs("PercentageLossKg"));
                handler(this, new PropertyChangedEventArgs("SaleableWeightKg"));
                handler(this, new PropertyChangedEventArgs("SaleRateRialPerKg"));
                handler(this, new PropertyChangedEventArgs("RawAmountRial"));
            }
        }
    }
}