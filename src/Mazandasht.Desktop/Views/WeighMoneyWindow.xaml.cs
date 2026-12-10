using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WeighMoneyWindow : DeskPage
    {
        private readonly bool reports;
        private long? selection;
        private bool filtered;

        public WeighMoneyWindow(bool reportOnly = false)
        {
            InitializeComponent();
            reports = reportOnly;
            Entry.Visibility = reports ? Visibility.Collapsed : Visibility.Visible;
            Party.ItemsSource = Database.GetParties();
            Kind.SelectedIndex = 0;
            RefreshData();
        }

        private string Operation { get { return (string)((ComboBoxItem)Kind.SelectedItem).Tag; } }

        private void KindChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Party == null || Kind.SelectedItem == null) return;
            bool direct = Operation == "WT_CASH";
            Party.Visibility = direct ? Visibility.Collapsed : Visibility.Visible;
            General.Visibility = direct ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Save(object sender, RoutedEventArgs e)
        {
            if (reports) return;
            try
            {
                string digits = Amount.Text.Trim();
                for (int i = 0; i < 10; i++)
                    digits = digits.Replace("۰۱۲۳۴۵۶۷۸۹"[i], (char)('0'+i)).Replace("٠١٢٣٤٥٦٧٨٩"[i], (char)('0'+i));
                long amount;
                if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out amount) || amount <= 0)
                    throw new ArgumentException("مبلغ را به ریال و با رقم صحیح مثبت وارد کنید.");
                int? party = null;
                if (Operation != "WT_CASH")
                {
                    if (Party.SelectedValue == null) throw new ArgumentException("طرف حساب را انتخاب کنید.");
                    party = Convert.ToInt32(Party.SelectedValue);
                }
                int id = DocumentService.CreateReviewDocument(Operation, DateTime.Now, party, amount, Notes.Text.Trim());
                Amount.Clear();
                Notes.Clear();
                Feedback.Text = "سند " + id + " در صف بررسی مدیر ثبت شد.";
                RefreshData();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "ثبت عملیات"); }
        }

        private static DataTable Query(string sql, bool filtered = false, long? party = null)
        {
            using (var db = Database.Open())
            using (var cmd = new SQLiteCommand(sql, db))
            {
                cmd.Parameters.AddWithValue("@filter", filtered ? 1 : 0);
                cmd.Parameters.AddWithValue("@party", (object)party ?? DBNull.Value);
                using (var reader = cmd.ExecuteReader())
                {
                    var table = new DataTable();
                    table.Load(reader);
                    return table;
                }
            }
        }

        private void RefreshData()
        {
            var balances = Query(@"SELECT PartyId,AccountName AS [طرف حساب],TipCount AS [تعداد انعام],
 Tips AS [جمع انعام],Paid AS [پرداخت],(Tips-Paid) AS [طلب شخص],DirectIncome AS [درآمد مستقیم],
 BilledIncome AS [درآمد به حساب],Collected AS [وصول],(BilledIncome-Collected) AS [طلب مجموعه] FROM (SELECT d.PartyId, COALESCE(p.Name,'درآمد مستقیم') AS AccountName, COUNT(CASE WHEN DocumentType='WT_TIP' THEN 1 END) TipCount, SUM(CASE WHEN DocumentType='WT_TIP' THEN AmountRial ELSE 0 END) Tips, SUM(CASE WHEN DocumentType='WT_PAY' THEN AmountRial ELSE 0 END) Paid, SUM(CASE WHEN DocumentType='WT_CASH' THEN AmountRial ELSE 0 END) DirectIncome, SUM(CASE WHEN DocumentType='WT_DUE' THEN AmountRial ELSE 0 END) BilledIncome, SUM(CASE WHEN DocumentType='WT_COLLECT' THEN AmountRial ELSE 0 END) Collected  FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId WHERE d.DocumentType IN ('WT_TIP','WT_PAY','WT_CASH','WT_DUE','WT_COLLECT') AND d.Status IN ('APPROVED','POSTED') GROUP BY d.PartyId,p.Name) ORDER BY AccountName,PartyId");
            if (balances.Columns.Contains("PartyId")) balances.Columns["PartyId"].ColumnMapping = MappingType.Hidden;
            Balances.AutoGeneratingColumn -= HideId;
            Balances.AutoGeneratingColumn += HideId;
            Balances.ItemsSource = balances.DefaultView;
            decimal total = 0;
            foreach (DataRow row in balances.Rows)
                total += Convert.ToDecimal(row["درآمد مستقیم"]) + Convert.ToDecimal(row["درآمد به حساب"]);
            Total.Text = "جمع درآمد قطعی باسکول: " + total.ToString("N0") + " ریال";
            LoadRows();
        }

        private void HideId(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            if (e.PropertyName == "PartyId") e.Cancel = true;
        }

        private void LoadRows()
        {
            var table = Query(@"SELECT DocumentNo AS [شماره سند],DocumentDate AS [تاریخ],AccountName AS [طرف حساب],
 Operation AS [عملیات],AmountRial AS [مبلغ ریال],Status AS [وضعیت],Notes AS [توضیحات]
 FROM (SELECT d.*,COALESCE(p.Name,'درآمد مستقیم') AccountName, CASE DocumentType WHEN 'WT_TIP' THEN 'انعام' WHEN 'WT_PAY' THEN 'پرداخت انعام' WHEN 'WT_CASH' THEN 'درآمد مستقیم' WHEN 'WT_DUE' THEN 'درآمد به حساب' ELSE 'وصول' END Operation  FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId WHERE d.DocumentType IN ('WT_TIP','WT_PAY','WT_CASH','WT_DUE','WT_COLLECT')) WHERE (@filter=0 OR PartyId IS @party) ORDER BY Id DESC", filtered, selection);
            foreach (DataRow row in table.Rows)
                row["تاریخ"] = DateTime.Parse(Convert.ToString(row["تاریخ"]), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToString("g", CultureInfo.GetCultureInfo("fa-IR"));
            Rows.ItemsSource = table.DefaultView;
        }

        private void ShowDetail(object sender, MouseButtonEventArgs e)
        {
            var row = Balances.SelectedItem as DataRowView;
            if (row == null) return;
            filtered = true;
            selection = row["PartyId"] == DBNull.Value ? (long?)null : Convert.ToInt64(row["PartyId"]);
            FilterLabel.Text = Convert.ToString(row["طرف حساب"]);
            LoadRows();
            Tabs.SelectedIndex = 1;
        }

        private void ClearFilter(object sender, RoutedEventArgs e)
        {
            filtered = false;
            FilterLabel.Text = "";
            LoadRows();
        }
    }
}