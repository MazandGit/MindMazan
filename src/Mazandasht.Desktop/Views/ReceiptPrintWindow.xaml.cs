using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class ReceiptPrintWindow : Window
    {
        private readonly int _receiptId;
        private readonly ReceiptSnapshotModel _model;

        public ReceiptPrintWindow(int receiptId)
        {
            InitializeComponent();
            _receiptId = receiptId;
            _model = ReceiptSnapshotService.GetSnapshot(receiptId);
            SnapshotHashText.Text = "SHA-256: " + _model.SnapshotHash + " · نسخه متن: " + _model.LegalTextVersion;
            ReceiptViewer.Document = BuildDocument(_model);
        }

        private static FlowDocument BuildDocument(ReceiptSnapshotModel model)
        {
            var document = new FlowDocument {
                PageWidth = 793.7,
                PageHeight = 1122.5,
                PagePadding = new Thickness(42),
                ColumnWidth = double.PositiveInfinity,
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11
            };
            AddParagraph(document, string.IsNullOrWhiteSpace(model.CompanyName) ? "نام شرکت در تنظیمات ثبت نشده" : model.CompanyName,
                20, FontWeights.Bold, TextAlignment.Center);
            if (!string.IsNullOrWhiteSpace(model.CompanyAddress)) AddParagraph(document, model.CompanyAddress, 10, FontWeights.Normal, TextAlignment.Center);
            if (!string.IsNullOrWhiteSpace(model.CompanyPhone)) AddParagraph(document, "تلفن: " + model.CompanyPhone, 10, FontWeights.Normal, TextAlignment.Center);
            AddParagraph(document, model.ReceiptTitle, 18, FontWeights.Bold, TextAlignment.Center);
            AddParagraph(document, "شماره رسید: " + model.ReceiptNo + "    تاریخ صدور: " + model.GeneratedAtText, 10, FontWeights.Normal, TextAlignment.Center);
            AddRule(document);

            AddParagraph(document, "مشخصات طرف حساب", 13, FontWeights.Bold, TextAlignment.Right);
            AddParagraph(document, "نام: " + model.PartyName + "    کد: " + model.PartyCode + "    شناسه ملی: " + model.PartyNationalId,
                10, FontWeights.Normal, TextAlignment.Right);
            AddParagraph(document, "تلفن: " + model.PartyPhone + "    نشانی: " + model.PartyAddress, 10, FontWeights.Normal, TextAlignment.Right);
            AddParagraph(document, "سند مرجع: " + model.SourceDocumentNo + "    نوع: " + model.SourceDocumentType +
                "    تاریخ سند: " + model.DocumentDateText, 10, FontWeights.Normal, TextAlignment.Right);

            if (model.Items != null && model.Items.Count > 0)
            {
                AddParagraph(document, "ریز اقلام فاکتور", 13, FontWeights.Bold, TextAlignment.Right);
                var table = CreateTable(new double[] { 0.6, 2.2, 1.2, 1.1, 0.8, 1.2, 1.4 },
                    new[] { "ردیف", "محصول", "درجه", "وزن kg", "سبد", "فی ریال", "مبلغ ریال" });
                foreach (var item in model.Items)
                    AddRow(table, new[] { item.LineNo.ToString(CultureInfo.InvariantCulture), item.ProductName, item.GradeName,
                        item.WeightText, item.BasketCount.ToString(CultureInfo.InvariantCulture), item.UnitPriceText, FormatRial(item.AmountRial) });
                document.Blocks.Add(table);
            }

            if (model.Payments != null && model.Payments.Count > 0)
            {
                AddParagraph(document, "ریز پرداخت‌ها و ابزارهای مالی", 13, FontWeights.Bold, TextAlignment.Right);
                var table = CreateTable(new double[] { 1.5, 1.0, 1.4, 1.4, 1.5, 1.1 },
                    new[] { "سند پرداخت", "روش", "مبلغ ریال", "تخصیص ریال", "چک / سررسید", "وضعیت ابزار" });
                foreach (var payment in model.Payments)
                    AddRow(table, new[] { payment.DocumentNo, payment.Method, FormatRial(payment.PaymentAmountRial),
                        FormatRial(payment.AllocatedAmountRial), payment.ChequeNo + " / " + payment.DueDateText,
                        payment.InstrumentStatus });
                document.Blocks.Add(table);
            }

            if (model.Allocations != null && model.Allocations.Count > 0)
            {
                AddParagraph(document, "فاکتورهای مقصد تخصیص پرداخت", 13, FontWeights.Bold, TextAlignment.Right);
                var table = CreateTable(new double[] { 1.8, 2.2, 1.5 },
                    new[] { "شماره فاکتور مقصد", "نوع فاکتور", "مبلغ تخصیص ریال" });
                foreach (var allocation in model.Allocations)
                    AddRow(table, new[] { allocation.TargetDocumentNo, allocation.TargetDocumentType, FormatRial(allocation.AllocatedAmountRial) });
                document.Blocks.Add(table);
            }

            AddRule(document);
            AddParagraph(document, "خلاصه مالی", 13, FontWeights.Bold, TextAlignment.Right);
            if (model.DocumentAmountRial > 0) AddParagraph(document, "مبلغ فاکتور / سند: " + FormatRial(model.DocumentAmountRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            if (model.DiscountAmountRial > 0) AddParagraph(document, "تخفیف: " + FormatRial(model.DiscountAmountRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            if (model.TaxAmountRial > 0) AddParagraph(document, "مالیات/عوارض: " + FormatRial(model.TaxAmountRial) + " ریال · نحوه اعمال: " + model.TaxTreatment, 11, FontWeights.Normal, TextAlignment.Right);
            if (model.OtherAdjustmentsRial > 0) AddParagraph(document, "سایر تعدیلات: " + FormatRial(model.OtherAdjustmentsRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            if (model.PaymentAmountRial > 0) AddParagraph(document, "مبلغ ابزارهای پرداخت: " + FormatRial(model.PaymentAmountRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            AddParagraph(document, "مجموع تخصیص: " + FormatRial(model.AllocatedAmountRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            if (model.DocumentAmountRial > 0) AddParagraph(document, "مانده فاکتور: " + FormatRial(model.RemainingAmountRial) + " ریال", 12, FontWeights.Bold, TextAlignment.Right);
            if (model.PaymentAmountRial > 0) AddParagraph(document, "اعتبار تخصیص‌نیافته: " + FormatRial(model.AvailableCreditRial) + " ریال", 11, FontWeights.Normal, TextAlignment.Right);
            AddParagraph(document, "وضعیت: " + SettlementStateText(model.SettlementState), 12, FontWeights.Bold, TextAlignment.Right);
            AddParagraph(document, model.LegalText, 10, FontWeights.Normal, TextAlignment.Justify);

            AddRule(document);
            AddParagraph(document, "امضای پرداخت‌کننده / دریافت‌کننده: ........................................     امضای مسئول: ........................................",
                10, FontWeights.Normal, TextAlignment.Right);
            AddParagraph(document, "مهر شرکت", 10, FontWeights.Normal, TextAlignment.Left);
            AddParagraph(document, "نسخه متن: " + model.LegalTextVersion + " · این رسید از Snapshot مستقل تهیه شده است؛ تغییرات بعدی فاکتور یا پرداخت محتوای این رسید را تغییر نمی‌دهد.",
                8, FontWeights.Normal, TextAlignment.Center);
            return document;
        }

        private static Table CreateTable(double[] weights, string[] headers)
        {
            var table = new Table { CellSpacing = 0, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(0.5) };
            double total = 0;
            foreach (double value in weights) total += value;
            foreach (double value in weights) table.Columns.Add(new TableColumn { Width = new GridLength(value / total, GridUnitType.Star) });
            var group = new TableRowGroup();
            var header = new TableRow();
            foreach (string value in headers) header.Cells.Add(CreateCell(value, true));
            group.Rows.Add(header);
            table.RowGroups.Add(group);
            return table;
        }

        private static void AddRow(Table table, string[] values)
        {
            var row = new TableRow();
            foreach (string value in values) row.Cells.Add(CreateCell(value, false));
            table.RowGroups[0].Rows.Add(row);
        }

        private static TableCell CreateCell(string value, bool header)
        {
            var paragraph = new Paragraph(new Run(value ?? "")) { Margin = new Thickness(3), TextAlignment = TextAlignment.Center };
            return new TableCell(paragraph) {
                BorderBrush = Brushes.Gray, BorderThickness = new Thickness(0.35), Padding = new Thickness(3),
                Background = header ? new SolidColorBrush(Color.FromRgb(235,239,236)) : Brushes.White,
                FontWeight = header ? FontWeights.Bold : FontWeights.Normal
            };
        }

        private static void AddParagraph(FlowDocument document, string text, double size, FontWeight weight, TextAlignment alignment)
        {
            document.Blocks.Add(new Paragraph(new Run(text ?? "")) {
                FontSize = size, FontWeight = weight, TextAlignment = alignment, Margin = new Thickness(0,4,0,4)
            });
        }

        private static void AddRule(FlowDocument document)
        {
            document.Blocks.Add(new Paragraph(new Run("────────────────────────────────────────────────────────────────────────")) {
                Foreground = Brushes.Gray, Margin = new Thickness(0,5,0,5), TextAlignment = TextAlignment.Center
            });
        }

        private static string SettlementStateText(string state)
        {
            switch (state)
            {
                case "SETTLED_FINAL": return "تسویه قطعی بر اساس ابزارهای تأییدشده";
                case "PENDING_CHEQUE_CLEARANCE": return "در انتظار وصول / پاس چک";
                case "PARTIAL": return "تسویه جزئی؛ دارای مانده";
                case "UNPAID": return "تسویه نشده";
                case "PAYMENT_RECORDED": return "پرداخت / دریافت ثبت‌شده";
                default: return state ?? "";
            }
        }

        private static string FormatRial(long amount)
        {
            return amount.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;
                var paginator = ((IDocumentPaginatorSource)ReceiptViewer.Document).DocumentPaginator;
                paginator.PageSize = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
                dialog.PrintDocument(paginator, _model.ReceiptNo);
                ReceiptSnapshotService.MarkPrinted(_receiptId);
                StatusText.Text = "چاپ ثبت شد. Snapshot رسید بدون تغییر باقی ماند.";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}