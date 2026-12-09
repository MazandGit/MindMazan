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
                var dialog = new PrintDialog();
                dialog.PrintTicket.PageMediaSize = new PageMediaSize(210 * mm, 99 * mm);
                if (dialog.ShowDialog() != true) return;
                var page = new StackPanel
                {
                    Width = Math.Min(210 * mm, dialog.PrintableAreaWidth),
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
                if (page.DesiredSize.Height > Math.Min(99 * mm, dialog.PrintableAreaHeight))
                    throw new InvalidOperationException("اطلاعات قبض در محدوده چاپ جا نمی‌شود.");
                page.Arrange(new Rect(page.DesiredSize));
                dialog.PrintVisual(page, row.DocumentNo);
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
