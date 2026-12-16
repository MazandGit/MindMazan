using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class StaffWindow : Window
    {
        private ObservableCollection<StaffRow> rows = new ObservableCollection<StaffRow>();
        private StaffPage page;
        private string query = "";
        private bool active;
        private bool busy;
        private bool initialized;

        public StaffWindow() { InitializeComponent(); }

        private bool Commit() => Roster.CommitEdit(DataGridEditingUnit.Cell, true)
            && Roster.CommitEdit(DataGridEditingUnit.Row, true);
        private bool CanLeave() => !busy && Commit() && (!rows.Any(r => r.Changed) ||
            MessageBox.Show(this, "تغییرات ذخیره نشده کنار گذاشته شود؟", "مازن",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);
        private void CheckClose(object sender, CancelEventArgs e) { e.Cancel = !CanLeave(); }

        private async Task LoadPage(int index, string search, bool only, bool save = false)
        {
            if (busy || (save ? !Commit() : !CanLeave())) return;
            busy = true;
            Surface.IsEnabled = false;
            bool saved = false;
            try
            {
                if (!initialized)
                {
                    await Task.Run(() => StaffStore.Initialize());
                    initialized = true;
                }
                if (save)
                {
                    var snapshot = rows.ToList();
                    if (!snapshot.Any(r => r.Changed)) { Note.Text = "تغییری برای ذخیره وجود ندارد."; return; }
                    await Task.Run(() => StaffStore.Save(snapshot));
                    saved = true;
                    rows.Clear();
                    page = null;
                    Summary.ItemsSource = null;
                    Totals.Text = "";
                }
                var data = await Task.Run(() => StaffStore.Read(search, only, index));
                page = data;
                query = search;
                active = only;
                Query.Text = query;
                OnlyActive.IsChecked = active;
                rows = new ObservableCollection<StaffRow>(page.Rows);
                Roster.ItemsSource = rows;
                Summary.ItemsSource = page.Groups;
                int count = page.Groups.Sum(g => g.Count);
                int pages = Math.Max(1, (count + StaffStore.Size - 1) / StaffStore.Size);
                Prev.IsEnabled = page.Index > 0;
                Next.IsEnabled = page.Index + 1 < pages;
                Position.Text = string.Format("صفحه {0} از {1}", page.Index+1, pages);
                Totals.Text = string.Format("کل {0:N0}    •    فعال {1:N0}    •    فعال بدون نرخ {2:N0}    •    برآورد روزانه {3:N0} ریال",
                    count, page.Groups.Sum(g => g.Active), page.Groups.Sum(g => g.Missing), page.Groups.Sum(g => g.Total));
                Note.Text = (saved ? "ذخیره شد. " : "") + "گزارش بر اساس آخرین ذخیره • " + Scope();
            }
            catch (Exception ex)
            {
                Note.Text = (saved ? "ذخیره انجام شد. برای بازیابی نمایش دوباره جست‌وجو کنید. " : "") + ex.Message;
            }
            finally
            {
                busy = false;
                Surface.IsEnabled = true;
                Roster.IsEnabled = page != null;
                if (page == null) Next.IsEnabled = Prev.IsEnabled = false;
            }
        }

        private string Scope() => (query == "" ? "همه واحدها" : "جست‌وجو «" + query + "»") +
            (active ? " • فقط فعال" : " • تمام وضعیت‌ها");
        private async void Start(object s, RoutedEventArgs e) { await LoadPage(0, "", false); }
        private async void Previous(object s, RoutedEventArgs e) { await LoadPage(page.Index-1, query, active); }
        private async void Following(object s, RoutedEventArgs e) { await LoadPage(page.Index+1, query, active); }
        private async void Search(object s, RoutedEventArgs e) { await LoadPage(0, Query.Text.Trim(), OnlyActive.IsChecked == true); }
        private void SearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Search(s,e); } }
        private async void ClearFilter(object s, RoutedEventArgs e) { await LoadPage(0, "", false); }
        private async void Save(object s, RoutedEventArgs e) { if (page != null) await LoadPage(0, query, active, true); }

        private void Add(object s, RoutedEventArgs e)
        {
            if (page == null || !Commit()) return;
            Tabs.SelectedIndex = 0;
            var row = new StaffRow();
            rows.Add(row);
            Roster.ScrollIntoView(row, Roster.Columns[0]);
            Roster.CurrentCell = new DataGridCellInfo(row, Roster.Columns[0]);
            Roster.Focus();
            Roster.BeginEdit();
        }

        private void GridKey(object s, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || Roster.CurrentItem == null ||
                Roster.Items.IndexOf(Roster.CurrentItem) < Roster.Items.Count - 2) return;
            e.Handled = true;
            Add(s,e);
        }

        private void Payroll(object sender, RoutedEventArgs e)
        {
            if (!Commit() || rows.Any(r => r.Changed))
            { Note.Text = "ابتدا تغییرات کارکنان را ذخیره کنید."; return; }
            var row = Roster.SelectedItem as StaffRow;
            if (row == null || row.Id == 0 || Roster.SelectedItems.Count != 1 || Tabs.SelectedIndex != 0)
            { Note.Text = "در پرونده کارکنان یک نفر را انتخاب کنید."; return; }
            new PayrollWindow(row) { Owner = this }.ShowDialog();
        }

        private void Print(object s, RoutedEventArgs e)
        {
            if (page == null || !Commit()) return;
            if (rows.Any(r => r.Changed)) { Note.Text = "پیش از چاپ تغییرات را ذخیره کنید."; return; }
            try
            {
                var printer = new PrintDialog();
                if (printer.ShowDialog() != true) return;
                var doc = new FlowDocument { FlowDirection = FlowDirection.RightToLeft,
                    PageWidth = printer.PrintableAreaWidth, PageHeight = printer.PrintableAreaHeight,
                    ColumnWidth = printer.PrintableAreaWidth, PagePadding = new Thickness(30), FontFamily = FontFamily, FontSize = 12 };
                var now = DateTime.Now;
                var cal = new System.Globalization.PersianCalendar();
                doc.Blocks.Add(new Paragraph(new Bold(new Run(string.Format("MindMazan | برآورد کارکنان   {0}/{1:00}/{2:00}",
                    cal.GetYear(now), cal.GetMonth(now), cal.GetDayOfMonth(now))))));
                doc.Blocks.Add(new Paragraph(new Run(Scope() + Environment.NewLine + Totals.Text)));
                foreach (var g in page.Groups)
                    doc.Blocks.Add(new Paragraph(new Run(string.Format("{0}   |   فعال {1} از {2}   |   بدون نرخ {3}   |   جمع {4:N0} ریال   |   میانگین {5} ریال",
                        g.Unit, g.Active, g.Count, g.Missing, g.Total, g.Average?.ToString("N0") ?? "—"))));
                doc.Blocks.Add(new Paragraph(new Run("فقط کارکنان فعال دارای نرخ • فاقد اثر حسابداری")));
                printer.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "MindMazan • کارکنان");
            }
            catch (Exception ex) { Note.Text = "خطای چاپ • " + ex.Message; }
        }
    }
}
