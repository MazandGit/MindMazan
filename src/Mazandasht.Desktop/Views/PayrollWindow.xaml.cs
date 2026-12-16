using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class PayrollWindow : Window
    {
        private readonly StaffRow staff;
        private readonly PersianCalendar calendar = new PersianCalendar();
        private readonly string[] labels = { "روز کارکرد", "نرخ روزانه", "اضافه‌کاری", "مزایا و پاداش",
            "کسورات بدون مساعده", "مانده اول دوره", "مساعده این ماه", "پرداخت بدون مساعده" };
        private readonly TextBox[] fields = new TextBox[8];
        private PayrollReview draft;
        private bool filling = true, dirty;
        private string month;

        internal PayrollWindow(StaffRow row)
        {
            staff = row;
            InitializeComponent();
            for (int i=0; i<labels.Length; i++)
            {
                var cell = new StackPanel { Margin = new Thickness(4) };
                cell.Children.Add(new TextBlock { Text=labels[i], Margin=new Thickness(0,0,0,4) });
                fields[i] = new TextBox { FlowDirection=FlowDirection.LeftToRight };
                fields[i].TextChanged += Changed;
                cell.Children.Add(fields[i]);
                Inputs.Children.Add(cell);
            }
            var now = DateTime.Today;
            Period.Text = string.Format(CultureInfo.InvariantCulture,"{0:0000}/{1:00}",calendar.GetYear(now),calendar.GetMonth(now));
            filling=false;
            Reload(null,null);
        }

        private static string Digits(string s)
        {
            for (int i=0;i<10;i++)
                s=s.Replace((char)('۰'+i),(char)('0'+i)).Replace((char)('٠'+i),(char)('0'+i));
            return s.Trim();
        }

        private bool Discard() => !dirty || MessageBox.Show(this,"تغییرات ذخیره نشده کنار گذاشته شود؟",
            "مازن",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        private void ClosingForm(object sender, CancelEventArgs e) { e.Cancel=!Discard(); }

        private void Reload(object sender, RoutedEventArgs e)
        {
            if (!Discard()) return;
            try
            {
                string key=Digits(Period.Text);
                int year, number;
                if (key.Length!=7 || key[4]!='/' || !int.TryParse(key.Substring(0,4),out year) ||
                    !int.TryParse(key.Substring(5),out number) || year<1200 || year>1600 || number<1 || number>12)
                    throw new ArgumentException("ماه شمسی را مانند ۱۴۰۵/۰۹ وارد کنید.");
                var first=calendar.ToDateTime(year,number,1,0,0,0,0);
                var existing=PayrollStore.Read(first,staff.Id).SingleOrDefault();
                filling=true;
                month=key;
                draft=existing ?? new PayrollReview { Start=first, StaffId=staff.Id, Code=staff.Code,
                    Name=staff.FullName, Unit=staff.Unit };
                Person.Text=draft.Code+"   •   "+draft.Name+"   /   "+draft.Unit+"   /   "+month;
                var values=new[]{draft.Days,draft.Rate,draft.Overtime,draft.Benefits,draft.Deductions,
                    draft.Opening,draft.Advances,draft.Paid};
                for(int i=0;i<fields.Length;i++) fields[i].Text=values[i].ToString(CultureInfo.InvariantCulture);
                if(existing==null) fields[1].Text=staff.DailyRate ?? "";
                dirty=false;
                filling=false;
                Changed(null,null);
            }
            catch(Exception ex) { Message.Text=ex.Message; }
            finally { filling=false; }
        }

        private void RequireMonth()
        {
            if(draft==null || Digits(Period.Text)!=month)
                throw new InvalidOperationException("ابتدا ماه مورد نظر را بارگذاری کنید.");
        }

        private void Evaluate()
        {
            RequireMonth();
            var v=new long[8];
            for(int i=0;i<v.Length;i++)
                if(!long.TryParse(Digits(fields[i].Text),i==5?NumberStyles.AllowLeadingSign:NumberStyles.None,
                    CultureInfo.InvariantCulture,out v[i]))
                    throw new ArgumentException(labels[i]+" را به صورت عدد صحیح معتبر وارد کنید.");
            draft.Days=v[0]; draft.Rate=v[1]; draft.Overtime=v[2]; draft.Benefits=v[3];
            draft.Deductions=v[4]; draft.Opening=v[5]; draft.Advances=v[6]; draft.Paid=v[7];
            var p=draft.Calculate();
            Result.Text=string.Format("ناخالص {0:N0}   |   خالص {1:N0}   |   مانده {2:N0} ریال",p.Gross,p.Net,p.Balance);
        }

        private void Changed(object sender, TextChangedEventArgs e)
        {
            if(filling) return;
            if(sender!=null && sender!=Period) dirty=true;
            try
            {
                Evaluate();
                Message.Text=dirty || draft.Revision==0 ? "ذخیره نشده" : "نسخه ذخیره‌شده "+draft.Revision;
            }
            catch(Exception ex) { Result.Text="—"; Message.Text=ex.Message; }
        }

        private void Save(object sender,RoutedEventArgs e)
        {
            try
            {
                Evaluate();
                if(!dirty && draft.Revision>0) { Message.Text="تغییری ثبت نشده است."; return; }
                PayrollStore.Save(draft);
                dirty=false;
                Message.Text="پیش‌نویس ذخیره شد • نسخه "+draft.Revision;
            }
            catch(Exception ex) { Message.Text=ex.Message; }
        }

        private void Print(object sender,RoutedEventArgs e)
        {
            try
            {
                Evaluate();
                if(dirty || draft.Revision==0) throw new InvalidOperationException("ابتدا پیش‌نویس را ذخیره کنید.");
                var dialog=new PrintDialog();
                if(dialog.ShowDialog()!=true) return;
                var doc=new FlowDocument { FlowDirection=FlowDirection.RightToLeft, FontFamily=FontFamily,
                    PageWidth=dialog.PrintableAreaWidth,PageHeight=dialog.PrintableAreaHeight,
                    ColumnWidth=dialog.PrintableAreaWidth,PagePadding=new Thickness(28),FontSize=13 };
                doc.Blocks.Add(new Paragraph(new Bold(new Run("MindMazan | پیش‌نویس حقوق • ریال • نسخه "+draft.Revision))));
                doc.Blocks.Add(new Paragraph(new Run(Person.Text)));
                for(int i=0;i<fields.Length;i++)
                    doc.Blocks.Add(new Paragraph(new Run(labels[i]+"    "+fields[i].Text)));
                doc.Blocks.Add(new Paragraph(new Bold(new Run(Result.Text))));
                doc.Blocks.Add(new Paragraph(new Run("فاقد اثر حسابداری و اعتبار رسید پرداخت")));
                dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,"پیش‌نویس حقوق");
            }
            catch(Exception ex) { Message.Text=ex.Message; }
        }

        private static string Cell(string value)
        {
            var clean=value.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
            if(clean.Length>0 && "=+-@".Contains(clean[0])) clean="'"+clean;
            return "\"" + clean.Replace("\"","\"\"") + "\"";
        }

        private void Analyze(object sender,RoutedEventArgs e)
        {
            try
            {
                RequireMonth();
                var items=PayrollStore.Read(draft.Start,0);
                if(items.Count==0) { Message.Text="پیش‌نویس ذخیره‌شده‌ای برای این ماه وجود ندارد."; return; }
                var totals=new StringBuilder("آخرین نسخه‌های ذخیره‌شده • "+month+" • ریال");
                foreach(var group in items.GroupBy(x=>x.Unit))
                {
                    decimal due=0,credit=0,net=0,days=0;
                    foreach(var item in group)
                    {
                        var estimate=item.Calculate();
                        net+=estimate.Net;
                        days+=item.Days;
                        if(estimate.Balance>0) due+=estimate.Balance; else credit-=(decimal)estimate.Balance;
                    }
                    totals.AppendLine();
                    totals.AppendFormat("{0} • {1} نفر • {2:N0} نفرروز • خالص {3:N0} • پرداختنی {4:N0} • به نفع مجموعه {5:N0}",
                        group.Key,group.Count(),days,net,due,credit);
                }
                Message.Text=totals.ToString();
            }
            catch(Exception ex) { Message.Text=ex.Message; }
        }

        private void Export(object sender,RoutedEventArgs e)
        {
            try
            {
                RequireMonth();
                if(dirty) throw new InvalidOperationException("تغییرات را ذخیره یا ماه را دوباره بارگذاری کنید.");
                var list=PayrollStore.Read(draft.Start,0);
                if(list.Count==0) throw new InvalidOperationException("برای این ماه پیش‌نویسی ذخیره نشده است.");
                var dialog=new Microsoft.Win32.SaveFileDialog { Filter="CSV (*.csv)|*.csv", FileName="MindMazan-Review-"+month.Replace('/','-')+".csv" };
                if(dialog.ShowDialog(this)!=true) return;
                var text=new StringBuilder("ماه,وضعیت,کد,نام,واحد,نسخه,روز,نرخ ریال,اضافه‌کاری,مزایا,کسورات,اول دوره,مساعده,پرداخت عادی,ناخالص,خالص,مانده ریال");
                decimal due=0,credit=0;
                foreach(var row in list)
                {
                    var p=row.Calculate();
                    if(p.Balance>0) due+=p.Balance; else credit-=(decimal)p.Balance;
                    text.AppendLine();
                    text.Append(string.Join(",",month,"REVIEW",Cell(row.Code),Cell(row.Name),Cell(row.Unit),row.Revision,
                        row.Days,row.Rate,row.Overtime,row.Benefits,row.Deductions,row.Opening,row.Advances,row.Paid,p.Gross,p.Net,p.Balance));
                }
                File.WriteAllText(dialog.FileName,text.ToString(),new UTF8Encoding(true));
                Message.Text=string.Format("{0} پیش‌نویس • پرداختنی {1:N0} ریال • مانده به نفع مجموعه {2:N0} ریال",list.Count,due,credit);
            }
            catch(Exception ex) { Message.Text=ex.Message; }
        }
    }
}
