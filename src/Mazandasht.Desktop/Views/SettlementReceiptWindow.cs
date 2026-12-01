using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    /// <summary>A4 RTL print preview for a frozen settlement receipt snapshot.</summary>
    public sealed class SettlementReceiptWindow : Window
    {
        private readonly SettlementReceiptSnapshot _snapshot;
        private readonly FlowDocument _document;

        public SettlementReceiptWindow(SettlementReceiptSnapshot snapshot)
        {
            _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            Title = "پیش‌نمایش رسید تسویه " + snapshot.ReceiptNo;
            Width = 1080;
            Height = 860;
            MinWidth = 900;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FlowDirection = FlowDirection.RightToLeft;
            Background = new SolidColorBrush(Color.FromRgb(244, 246, 249));

            _document = BuildDocument(snapshot);
            var root = new DockPanel { Margin = new Thickness(14) };
            var toolbar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
            var print = new Button { Content = "چاپ رسید روی کاغذ A4", Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0) };
            print.Click += Print_Click;
            var close = new Button { Content = "بستن", Padding = new Thickness(18, 8, 18, 8) };
            close.Click += (s, e) => Close();
            toolbar.Children.Add(print);
            toolbar.Children.Add(close);
            DockPanel.SetDock(toolbar, Dock.Top);
            root.Children.Add(toolbar);

            var viewer = new FlowDocumentScrollViewer
            {
                Document = _document,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsToolBarVisible = false,
                Zoom = 85,
                Background = Brushes.White,
                Padding = new Thickness(12)
            };
            root.Children.Add(viewer);
            Content = root;
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;
            try
            {
                var paginator = ((IDocumentPaginatorSource)_document).DocumentPaginator;
                paginator.PageSize = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
                dialog.PrintDocument(paginator, "رسید تسویه " + _snapshot.ReceiptNo);
                SettlementReceiptService.MarkPrinted(_snapshot.ReceiptId);
            }
            catch (Exception ex)
            {
                MessageBox.Show("چاپ رسید انجام نشد:\n" + ex.Message, "مازندشت", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static FlowDocument BuildDocument(SettlementReceiptSnapshot s)
        {
            var doc = new FlowDocument
            {
                FlowDirection = FlowDirection.RightToLeft,
                FontFamily = new FontFamily("Tahoma"),
                FontSize = 10.5,
                PageWidth = 793.7,
                PageHeight = 1122.5,
                PagePadding = new Thickness(42),
                ColumnGap = 0,
                ColumnWidth = 793.7
            };

            var heading = new Paragraph(new Run(s.InvoiceType == "PURCHASE" ? "رسید تسویه فاکتور خرید" : "رسید تسویه فاکتور فروش بارفروش"))
            {
                TextAlignment = TextAlignment.Center,
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            doc.Blocks.Add(heading);
            var sub = new Paragraph(new Run("شماره رسید: " + s.ReceiptNo + "    |    تاریخ صدور: " + DisplayDate(s.ReceiptDate)))
            {
                TextAlignment = TextAlignment.Center,
                FontSize = 9,
                Foreground = Brushes.DimGray,
                Margin = new Thickness(0, 0, 0, 12)
            };
            doc.Blocks.Add(sub);

            AddSectionTitle(doc, "مشخصات طرف‌حساب و فاکتور");
            var meta = new Table { CellSpacing = 0 };
            AddColumns(meta, 4);
            var metaBody = new TableRowGroup();
            meta.RowGroups.Add(metaBody);
            AddKeyValueRow(metaBody, "نام طرف‌حساب", s.PartyName, "کد طرف‌حساب", s.PartyCode);
            AddKeyValueRow(metaBody, "کد ملی/شناسه", s.PartyNationalId, "تلفن", s.PartyPhone);
            AddKeyValueRow(metaBody, "نشانی", s.PartyAddress, "شماره فاکتور", s.InvoiceNo);
            AddKeyValueRow(metaBody, "تاریخ فاکتور", DisplayDate(s.InvoiceDate), "شناسه باسکول خروجی", s.SourceWeighTicketNo);
            doc.Blocks.Add(meta);

            AddSectionTitle(doc, "ریز اقلام فاکتور");
            var lineTable = new Table { CellSpacing = 0 };
            var lineColumns = s.InvoiceType == "PURCHASE" ? 8 : 9;
            AddColumns(lineTable, lineColumns);
            var lineHead = new TableRowGroup();
            lineTable.RowGroups.Add(lineHead);
            var lineBody = new TableRowGroup();
            lineTable.RowGroups.Add(lineBody);
            if (s.InvoiceType == "PURCHASE")
                AddRow(lineHead, "محصول", "ردیف‌های باسکول", "وزن ورودی", "افت٪", "افت وزنی", "ضایعات", "وزن قابل پرداخت", "فی خرید / مبلغ");
            else
                AddRow(lineHead, "محصول", "درجه", "وزن تخصیصی", "افت٪", "افت وزنی", "افت اضافی", "وزن قابل فروش", "فی فروش", "مبلغ");
            foreach (var line in s.Lines)
            {
                if (s.InvoiceType == "PURCHASE")
                    AddRow(lineBody, line.ProductName, line.TicketNumbers, Kg(line.SourceWeightKg), Pct(line.LossPercent),
                        Kg(line.PercentageLossKg), Kg(line.WasteKg), Kg(line.PayableWeightKg),
                        Kg(line.UnitRateRial) + " / " + Rial(line.AmountRial));
                else
                    AddRow(lineBody, line.ProductName, line.Grade, Kg(line.AllocatedWeightKg), Pct(line.LossPercent),
                        Kg(line.PercentageLossKg), Kg(line.AdditionalLossKg), Kg(line.SaleableWeightKg),
                        Rial((long)Math.Round(line.UnitRateRial, MidpointRounding.AwayFromZero)), Rial(line.AmountRial));
            }
            doc.Blocks.Add(lineTable);

            AddSectionTitle(doc, "خلاصه محاسبات مالی");
            var totals = new Table { CellSpacing = 0 };
            AddColumns(totals, 4);
            var totalsBody = new TableRowGroup();
            totals.RowGroups.Add(totalsBody);
            AddKeyValueRow(totalsBody, s.InvoiceType == "PURCHASE" ? "جمع مبنای خرید" : "فروش ناخالص", Rial(s.BaseAmountRial),
                s.InvoiceType == "PURCHASE" ? "تخفیف" : "کمیسیون بارفروش", Rial(s.InvoiceType == "PURCHASE" ? s.DiscountRial : s.CommissionRial));
            AddKeyValueRow(totalsBody, "مالیات بر ارزش افزوده", Rial(s.VatRial), "کرایه", Rial(s.FreightRial));
            AddKeyValueRow(totalsBody, s.InvoiceType == "PURCHASE" ? "کمیسیون/هزینه" : "سایر کسورات", Rial(s.InvoiceType == "PURCHASE" ? s.CommissionRial + s.OtherCostsRial : s.OtherCostsRial),
                "مبلغ نهایی فاکتور", Rial(s.FinalAmountRial));
            if (s.InvoiceType == "SALES")
            {
                AddKeyValueRow(totalsBody, "صافی سیستمی", Rial(s.SystemNetRial), "صافی اعلامی بارفروش", Rial(s.DeclaredNetRial));
                AddKeyValueRow(totalsBody, "مغایرت اعلامی", Rial(s.VarianceRial), "اختلاف توافق‌شده", Rial(s.AgreementDifferenceRial));
            }
            doc.Blocks.Add(totals);

            AddSectionTitle(doc, "ریز پرداخت‌های پذیرفته‌شده");
            var paymentTable = new Table { CellSpacing = 0 };
            AddColumns(paymentTable, 6);
            var paymentHead = new TableRowGroup();
            paymentTable.RowGroups.Add(paymentHead);
            var paymentBody = new TableRowGroup();
            paymentTable.RowGroups.Add(paymentBody);
            AddRow(paymentHead, "تاریخ", "شماره رسید", "روش پرداخت", "مشخصات بانکی/چک", "مبلغ رسید", "مبلغ تخصیص‌یافته");
            foreach (var payment in s.Payments)
            {
                var instrument = payment.PaymentMethod == "ISSUED_CHEQUE" || payment.PaymentMethod == "RECEIVED_CHEQUE"
                    ? "چک " + payment.ChequeNumber + " · صیاد " + payment.SayadId + " · سررسید " + DisplayDate(payment.ChequeDueDate) + " · " + payment.ChequeStatus
                    : payment.BankName + (string.IsNullOrWhiteSpace(payment.BankAccountNumber) ? "" : " · " + payment.BankAccountNumber)
                      + (string.IsNullOrWhiteSpace(payment.Reference) ? "" : " · " + payment.Reference);
                AddRow(paymentBody, DisplayDate(payment.PaymentDate), payment.ReceiptNo, PaymentLabel(payment.PaymentMethod),
                    instrument, Rial(payment.ReceiptAmountRial), Rial(payment.AllocatedAmountRial));
            }
            doc.Blocks.Add(paymentTable);

            var paymentSummary = new Paragraph(new Run("جمع پرداخت تخصیص‌یافته: " + Rial(s.TotalAllocatedPaymentsRial)
                + "    |    مانده فاکتور: صفر ریال"))
            {
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 8, 0, 8),
                TextAlignment = TextAlignment.Right
            };
            doc.Blocks.Add(paymentSummary);

            if (s.ChequesPendingClearanceRial > 0)
            {
                var chequeWarning = new Paragraph(new Run("توجه: مبلغ " + Rial(s.ChequesPendingClearanceRial)
                    + " از پرداخت‌های این فاکتور مربوط به چک‌های پذیرفته‌شده و در انتظار وصول بانکی است."))
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 75, 20)),
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 4, 0, 8)
                };
                doc.Blocks.Add(chequeWarning);
            }

            AddSectionTitle(doc, "اقرار و تأیید تسویه");
            var legal = new Paragraph(new Run(s.LegalText ?? string.Empty))
            {
                TextAlignment = TextAlignment.Justify,
                LineHeight = 22,
                Margin = new Thickness(0, 0, 0, 18)
            };
            doc.Blocks.Add(legal);

            var signatures = new Table { CellSpacing = 0 };
            AddColumns(signatures, 2);
            var signatureRow = new TableRow();
            var signatureGroup = new TableRowGroup();
            signatures.RowGroups.Add(signatureGroup);
            signatureGroup.Rows.Add(signatureRow);
            signatureRow.Cells.Add(SignatureCell("نام و امضای فروشنده / بارفروش", s.PartyName));
            signatureRow.Cells.Add(SignatureCell("نام و امضای نماینده شرکت", "مازندشت"));
            doc.Blocks.Add(signatures);

            var footer = new Paragraph(new Run("این رسید بر مبنای اسناد ثبت‌شده در سامانه صادر شده است. شماره رسید و هش نسخه دیجیتال در سوابق سیستم نگهداری می‌شود."))
            {
                FontSize = 8,
                Foreground = Brushes.DimGray,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 20, 0, 0)
            };
            doc.Blocks.Add(footer);
            return doc;
        }

        private static void AddSectionTitle(FlowDocument doc, string text)
        {
            doc.Blocks.Add(new Paragraph(new Run(text))
            {
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(35, 66, 91)),
                Margin = new Thickness(0, 10, 0, 5)
            });
        }

        private static void AddColumns(Table table, int count)
        {
            for (int i = 0; i < count; i++) table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        }

        private static void AddKeyValueRow(TableRowGroup group, string key1, string value1, string key2, string value2)
        {
            var row = new TableRow();
            row.Cells.Add(Cell(key1 + ": " + (value1 ?? "—"), true));
            row.Cells.Add(Cell(value1 ?? "—", false));
            row.Cells.Add(Cell(key2 + ": " + (value2 ?? "—"), true));
            row.Cells.Add(Cell(value2 ?? "—", false));
            group.Rows.Add(row);
        }

        private static void AddRow(TableRowGroup group, params string[] values)
        {
            var row = new TableRow();
            foreach (var value in values) row.Cells.Add(Cell(value ?? "—", false));
            group.Rows.Add(row);
        }

        private static TableCell Cell(string value, bool label)
        {
            var paragraph = new Paragraph(new Run(value ?? "—"))
            {
                Margin = new Thickness(2),
                FontSize = 8.5,
                FontWeight = label ? FontWeights.SemiBold : FontWeights.Normal,
                TextAlignment = TextAlignment.Right
            };
            return new TableCell(paragraph)
            {
                Padding = new Thickness(4),
                BorderBrush = new SolidColorBrush(Color.FromRgb(218, 224, 231)),
                BorderThickness = new Thickness(0.5),
                Background = label ? new SolidColorBrush(Color.FromRgb(245, 248, 251)) : Brushes.White
            };
        }

        private static TableCell SignatureCell(string title, string name)
        {
            var panel = new Section();
            panel.Blocks.Add(new Paragraph(new Run(title)) { FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 4) });
            panel.Blocks.Add(new Paragraph(new Run(name ?? string.Empty)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 4) });
            panel.Blocks.Add(new Paragraph(new Run("امضا و اثر انگشت")) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 34, 0, 4) });
            return new TableCell(panel)
            {
                Padding = new Thickness(8),
                BorderBrush = new SolidColorBrush(Color.FromRgb(180, 190, 202)),
                BorderThickness = new Thickness(0.8)
            };
        }

        private static string Rial(long amount)
        {
            return amount.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال";
        }

        private static string Kg(decimal value)
        {
            return value.ToString("N2", CultureInfo.GetCultureInfo("fa-IR")) + " kg";
        }

        private static string Pct(decimal value)
        {
            return value.ToString("N2", CultureInfo.GetCultureInfo("fa-IR")) + "٪";
        }

        private static string PaymentLabel(string method)
        {
            if (method == "CASH") return "نقدی";
            if (method == "BANK_TRANSFER") return "انتقال بانکی";
            if (method == "ISSUED_CHEQUE") return "چک صادره";
            if (method == "RECEIVED_CHEQUE") return "چک دریافتی";
            return method ?? "—";
        }

        private static string DisplayDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "—";
            DateTime date;
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                return date.ToString("yyyy/MM/dd", CultureInfo.GetCultureInfo("fa-IR"));
            return value;
        }
    }
}
