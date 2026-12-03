using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class WorkforceWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler DataChanged;
        private int _sheetId;
        public WorkforceWindow()
        {
            InitializeComponent();
            WorkDateBox.SelectedDate=DateTime.Today;
            GenderBox.SelectedIndex=0;
            DriverBox.SelectedIndex=0;
            LoadDay();
        }
        private void LoadDay_Click(object sender,RoutedEventArgs e){try{LoadDay();}catch(Exception ex){StatusText.Text=ex.Message;}}
        private void LoadDay()
        {
            _sheetId=WorkforceService.GetOrCreateDailySheet(WorkDateBox.SelectedDate??DateTime.Today);
            var groups=WorkforceService.GetWorkGroups();
            AttendanceGroupBox.ItemsSource=groups;AllocationGroupBox.ItemsSource=groups;
            if(AttendanceGroupBox.Items.Count>0)AttendanceGroupBox.SelectedIndex=0;
            if(AllocationGroupBox.Items.Count>0)AllocationGroupBox.SelectedIndex=0;
            SourceBox.ItemsSource=WorkforceService.GetApprovedSources();
            AttendanceGrid.ItemsSource=WorkforceService.GetAttendance(_sheetId);
            AllocationGrid.ItemsSource=WorkforceService.GetAllocations(_sheetId);
            OverheadGrid.ItemsSource=WorkforceService.GetOverheads(_sheetId);
            RefreshSummary();
        }
        private void RefreshSummary()
        {
            var s=WorkforceService.GetSummary(_sheetId);
            HeadcountText.Text=(s.IndividualCount+s.AggregateCount).ToString("N0",CultureInfo.GetCultureInfo("fa-IR"));
            GenderText.Text=s.MaleCount.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"))+" / "+s.FemaleCount.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"));
            MinutesText.Text=s.DurationMinutes.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"));
            KgText.Text=s.AllocatedKg.ToString("N2",CultureInfo.GetCultureInfo("fa-IR"));
            OverheadText.Text=s.OverheadRial.ToString("N0",CultureInfo.GetCultureInfo("fa-IR"));
            StatusText.Text="وضعیت روز: "+s.Status+" — داده‌های حضور، تخصیص و سربار مستقل ثبت می‌شوند.";
        }
        private static int Int(TextBox box,string title)
        {int v;if(!int.TryParse(Normalize(box.Text),NumberStyles.Integer,CultureInfo.InvariantCulture,out v))throw new ArgumentException(title+" باید عدد صحیح باشد.");return v;}
        private static decimal Dec(TextBox box,string title)
        {decimal v;if(!decimal.TryParse(Normalize(box.Text),NumberStyles.Number,CultureInfo.InvariantCulture,out v))throw new ArgumentException(title+" نامعتبر است.");return v;}
        private static string Normalize(string s)
        {if(s==null)return "";const string fa="۰۱۲۳۴۵۶۷۸۹",ar="٠١٢٣٤٥٦٧٨٩";for(int i=0;i<10;i++){s=s.Replace(fa[i],(char)('0'+i));s=s.Replace(ar[i],(char)('0'+i));}return s.Replace("٬","").Replace(",","").Trim();}
        private void AddAttendance_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(AttendanceGroupBox.SelectedItem==null)throw new InvalidOperationException("گروه کاری را انتخاب کنید.");
                var group=(WorkGroupRow)AttendanceGroupBox.SelectedItem;
                string gender=((ComboBoxItem)GenderBox.SelectedItem).Tag.ToString();
                WorkforceService.AddAggregateAttendance(_sheetId,group.Code,gender,Int(CountBox,"تعداد"),Int(DurationBox,"مدت"),Int(OvertimeBox,"اضافه‌کار"),"");
                LoadDay();
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void AddAllocation_Click(object sender,RoutedEventArgs e)
        {
            try{
                if(AllocationGroupBox.SelectedValue==null)throw new InvalidOperationException("گروه کاری را انتخاب کنید.");
                var source=SourceBox.SelectedItem as WeighbridgeSourceOption;
                WorkforceService.AddAllocation(_sheetId,Convert.ToInt32(AllocationGroupBox.SelectedValue,CultureInfo.InvariantCulture),
                    source==null?(long?)null:source.Id,StageBox.Text,Dec(AllocatedKgBox,"تناژ"),Int(AllocationMinutesBox,"مدت"),
                    Int(AllocationOvertimeBox,"اضافه‌کار"),Int(MaleBox,"تعداد مرد"),Int(FemaleBox,"تعداد زن"),"");
                LoadDay();
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void AddOverhead_Click(object sender,RoutedEventArgs e)
        {
            try{
                string driver=((ComboBoxItem)DriverBox.SelectedItem).Tag.ToString();
                WorkforceService.AddOverheadPool(_sheetId,ExpenseCodeBox.Text,Int64(OverheadAmountBox,"مبلغ"),driver);
                LoadDay();
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private static long Int64(TextBox box,string title)
        {long v;if(!long.TryParse(Normalize(box.Text),NumberStyles.Integer,CultureInfo.InvariantCulture,out v))throw new ArgumentException(title+" باید عدد صحیح ریال باشد.");return v;}
        private void LockDay_Click(object sender,RoutedEventArgs e)
        {
            if(MessageBox.Show("روز جاری قفل شود؟ پس از آن فقط با فرآیند بازگشایی مدیریتی قابل اصلاح خواهد بود.","قفل روز",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{WorkforceService.LockDay(_sheetId,"قفل از پنجره کارکرد روزانه");LoadDay();if (DataChanged != null) DataChanged(this, EventArgs.Empty);}catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void ReopenDay_Click(object sender,RoutedEventArgs e)
        {
            try{WorkforceService.ReopenDay(_sheetId,ReopenReasonBox.Text);ReopenReasonBox.Clear();LoadDay();if (DataChanged != null) DataChanged(this, EventArgs.Empty);}
            catch(Exception ex){StatusText.Text=ex.Message;}
        }
        private void Close_Click(object sender,RoutedEventArgs e){if (RequestClose != null) RequestClose(this, EventArgs.Empty);}
    }
}