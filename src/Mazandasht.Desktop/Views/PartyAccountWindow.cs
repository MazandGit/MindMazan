using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    /// <summary>Read-only operational sub-ledger for one counterparty.</summary>
    public sealed class PartyAccountWindow : Window
    {
        private readonly int _partyId;
        private readonly TextBlock _balanceText;
        private readonly TextBlock _detailText;
        private readonly DataGrid _grid;

        public PartyAccountWindow(int partyId)
        {
            if (partyId <= 0) throw new ArgumentOutOfRangeException(nameof(partyId));
            _partyId = partyId;
            Title = "گردش حساب طرف‌حساب";
            Width = 1120;
            Height = 760;
            MinWidth = 900;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FlowDirection = FlowDirection.RightToLeft;
            Background = Brushes.White;

            var root = new DockPanel { Margin = new Thickness(18) };
            var header = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 12) };
            var title = new TextBlock { Text = "گردش حساب و مانده طرف‌حساب", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(30, 48, 68)) };
            _balanceText = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) };
            _detailText = new TextBlock { FontSize = 12, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap };
            header.Children.Add(title);
            header.Children.Add(_balanceText);
            header.Children.Add(_detailText);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            var refresh = new Button { Content = "به‌روزرسانی", Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 8, 0) };
            refresh.Click += (s, e) => LoadData();
            var close = new Button { Content = "بستن", Padding = new Thickness(18, 8, 18, 8) };
            close.Click += (s, e) => Close();
            footer.Children.Add(refresh);
            footer.Children.Add(close);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            _grid = new DataGrid
            {
                IsReadOnly = true,
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserSortColumns = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowHeaderWidth = 0,
                Margin = new Thickness(0, 8, 0, 0)
            };
            AddColumn("تاریخ", "DocumentDate", 125);
            AddColumn("شماره سند", "DocumentNo", 145);
            AddColumn("نوع سند", "DocumentType", 165);
            AddColumn("مبلغ (ریال)", "AmountRial", 140, "{0:N0}");
            AddColumn("اثر بر مانده", "EffectLabel", 145);
            AddColumn("مانده پس از سند (ریال)", "BalanceAfterRial", 180, "{0:N0}");
            AddColumn("وضعیت", "Status", 135);
            root.Children.Add(_grid);
            Content = root;
            LoadData();
        }

        private void AddColumn(string header, string path, double width, string format = null)
        {
            var binding = new Binding(path);
            if (!string.IsNullOrEmpty(format)) binding.StringFormat = format;
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = binding,
                Width = new DataGridLength(width)
            });
        }

        private void LoadData()
        {
            var summary = PartyAccountService.GetSummary(_partyId);
            var culture = CultureInfo.GetCultureInfo("fa-IR");
            var amount = Math.Abs(summary.BalanceRial).ToString("N0", culture);
            var label = summary.BalanceRial > 0 ? "بدهی ما به طرف‌حساب" :
                        summary.BalanceRial < 0 ? "بستانکاری/پیش‌پرداخت طرف‌حساب" :
                        summary.PendingReceiptsRial > 0 || summary.PendingInvoicesRial > 0 ? "مانده قطعی صفر؛ سند در انتظار تأیید" :
                        summary.ChequesPendingClearanceRial > 0 ? "تسویه بر مبنای چک پذیرفته‌شده؛ در انتظار وصول بانکی" :
                        "حساب تسویه است";
            _balanceText.Text = summary.PartyName + "  ·  " + label + ": " + amount + " ریال";
            _balanceText.Foreground = summary.BalanceRial == 0 && summary.PendingReceiptsRial == 0 && summary.PendingInvoicesRial == 0 && summary.ChequesPendingClearanceRial == 0 ? Brushes.SeaGreen :
                summary.BalanceRial > 0 ? new SolidColorBrush(Color.FromRgb(170, 72, 36)) :
                summary.BalanceRial < 0 ? new SolidColorBrush(Color.FromRgb(42, 103, 145)) :
                new SolidColorBrush(Color.FromRgb(160, 105, 28));
            _detailText.Text = "کد: " + summary.PartyCode
                + "   |   فاکتورهای تأییدشده: " + summary.ApprovedInvoicesRial.ToString("N0", culture) + " ریال"
                + "   |   پرداخت‌های پذیرفته‌شده: " + summary.ApprovedPaymentsRial.ToString("N0", culture) + " ریال"
                + "   |   فاکتورهای در انتظار تأیید: " + summary.PendingInvoicesRial.ToString("N0", culture) + " ریال"
                + "   |   رسیدهای در انتظار تأیید: " + summary.PendingReceiptsRial.ToString("N0", culture) + " ریال"
                + "   |   چک‌های در انتظار وصول: " + summary.ChequesPendingClearanceRial.ToString("N0", culture) + " ریال";
            _grid.ItemsSource = PartyAccountService.GetEntries(_partyId);
        }
    }
}
