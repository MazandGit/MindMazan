using System;
using System.Data.SQLite;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop
{
    public partial class MainWindow
    {
        private void PrintReceipt_Click(object sender, RoutedEventArgs e)
        {
            var row = ((FrameworkElement)sender).DataContext as WeighTicketRow;
            if (row == null) return;
            try
            {
                const double mm = 96.0 / 25.4;
                var sheet = new Canvas { Width = 210 * mm, Height = 297 * mm,
                    FlowDirection = FlowDirection.LeftToRight, Background = System.Windows.Media.Brushes.White };
                foreach (int boundary in new[] { 99, 198 })
                {
                    var cut = new System.Windows.Shapes.Line { X1 = 6 * mm, X2 = 204 * mm,
                        Y1 = boundary * mm, Y2 = boundary * mm, Stroke = System.Windows.Media.Brushes.Gray,
                        StrokeThickness = 0.6, StrokeDashArray = new System.Windows.Media.DoubleCollection { 4, 4 } };
                    sheet.Children.Add(cut);
                }
                var page = new StackPanel
                {
                    Width = 198 * mm,
                    FlowDirection = FlowDirection.RightToLeft,
                    Background = System.Windows.Media.Brushes.White
                };
                var fields = new[] {
                    "قبض باسکول   " + row.DocumentNo + "   |   " + row.Status,
                    row.DocumentDate + "   |   طرف حساب: " + row.PartyName,
                    "راننده: " + row.DriverName + "   |   خودرو: " + row.VehicleNo,
                    "محصول: " + row.ProductName,
                    "ناخالص: " + row.GrossKg + "   |   تار: " + row.TareKg + "   |   خالص: " + row.NetKg + " کیلوگرم"
                };
                foreach (string field in fields)
                    page.Children.Add(new TextBlock { Text = field, FontSize = 16,
                        Margin = new Thickness(18, 5, 18, 5), TextWrapping = TextWrapping.Wrap,
                        Foreground = System.Windows.Media.Brushes.Black });
                page.Measure(new Size(page.Width, double.PositiveInfinity));
                if (page.DesiredSize.Height > 87 * mm)
                    throw new InvalidOperationException("اطلاعات قبض در محدوده چاپ جا نمی‌شود.");
                sheet.Children.Add(page);
                Canvas.SetLeft(page, 6 * mm);
                Canvas.SetTop(page, 6 * mm);
                sheet.Measure(new Size(sheet.Width, sheet.Height));
                sheet.Arrange(new Rect(0, 0, sheet.Width, sheet.Height));
                var preview = new Window { Owner = this, Title = "پیش‌نمایش قبض " + row.DocumentNo,
                    Width = 550, Height = 700, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                var layout = new DockPanel();
                var print = new Button { Content = "انتخاب چاپگر و چاپ", Margin = new Thickness(6) };
                DockPanel.SetDock(print, Dock.Bottom);
                layout.Children.Add(print);
                var viewer = new Viewbox { Child = sheet, Margin = new Thickness(8) };
                layout.Children.Add(viewer);
                preview.Content = layout;
                print.Click += (button, args) => preview.DialogResult = true;
                if (preview.ShowDialog() != true) return;
                var dialog = new PrintDialog();
                dialog.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
                dialog.PrintTicket.PageOrientation = PageOrientation.Portrait;
                if (dialog.ShowDialog() != true) return;
                var media = dialog.PrintTicket.PageMediaSize;
                if (media == null || media.PageMediaSizeName != PageMediaSizeName.ISOA4 ||
                    dialog.PrintTicket.PageOrientation == PageOrientation.Landscape ||
                    dialog.PrintTicket.PageOrientation == PageOrientation.ReverseLandscape)
                    throw new InvalidOperationException("برای حفظ ابعاد قبض، کاغذ A4 عمودی را انتخاب کنید.");
                var printedPage = new System.Windows.Documents.FixedPage { Width = sheet.Width, Height = sheet.Height };
                viewer.Child = null;
                printedPage.Children.Add(sheet);
                var content = new System.Windows.Documents.PageContent();
                ((System.Windows.Markup.IAddChild)content).AddChild(printedPage);
                var document = new System.Windows.Documents.FixedDocument();
                document.DocumentPaginator.PageSize = new Size(sheet.Width, sheet.Height);
                document.Pages.Add(content);
                dialog.PrintDocument(document.DocumentPaginator, row.DocumentNo);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "چاپ قبض"); }
        }

        private void SendReceipt_Click(object sender, RoutedEventArgs e)
        {
            var item = (MenuItem)sender;
            var row = item.DataContext as WeighTicketRow;
            if (row == null) return;
            try
            {
                bool added = QueueReceipt(row.DocumentId, row.Status, (string)item.Tag);
                MessageBox.Show(added ? "درخواست در صف ثبت شد." : "درخواست این نسخه قبلاً ثبت شده است.");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "ارسال قبض"); }
        }

        private static bool QueueReceipt(int documentId, string status, string channel)
        {
            if (!(Session.IsAdministrator || Session.Role == "MANAGER"))
                throw new UnauthorizedAccessException("مجوز ارسال برای این حساب تعریف نشده است.");
            if (channel != "sms" && channel != "email" && channel != "messengers")
                throw new ArgumentException("کانال ناشناخته است.");
            using (var db = Database.Open())
            using (var tx = db.BeginTransaction())
            using (var cmd = new SQLiteCommand(db))
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"CREATE TABLE IF NOT EXISTS ReceiptDeliveryRequests(
                    DocumentId INTEGER NOT NULL REFERENCES Documents(Id) ON DELETE CASCADE,
                    DocumentStatus TEXT NOT NULL, Channel TEXT NOT NULL, ActorUserId INTEGER NOT NULL,
                    RequestedAt TEXT NOT NULL, PRIMARY KEY(DocumentId,DocumentStatus,Channel))";
                cmd.ExecuteNonQuery();
                cmd.CommandText = @"INSERT OR IGNORE INTO ReceiptDeliveryRequests
                    SELECT d.Id,d.Status,@channel,@user,@now FROM Documents d
                    JOIN WeighTickets w ON w.DocumentId=d.Id WHERE d.Id=@id AND d.Status=@status";
                cmd.Parameters.AddWithValue("@channel", channel);
                cmd.Parameters.AddWithValue("@id", documentId);
                cmd.Parameters.AddWithValue("@status", status);
                cmd.Parameters.AddWithValue("@user", Session.UserId);
                cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("o"));
                bool added = cmd.ExecuteNonQuery() == 1;
                if (!added)
                {
                    cmd.CommandText = "SELECT COUNT(*) FROM Documents WHERE Id=@id AND Status=@status";
                    if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
                        throw new InvalidOperationException("قبض تغییر کرده است. فهرست را تازه‌سازی کنید.");
                }
                else
                {
                    cmd.CommandText = @"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
                        VALUES(@user,'QUEUE_DELIVERY','WeighTicket',@id,@now,@channel)";
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                return added;
            }
        }
    }
}
