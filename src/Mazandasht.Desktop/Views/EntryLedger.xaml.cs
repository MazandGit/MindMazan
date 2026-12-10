using System;
using System.Data;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class EntryLedger : DeskPage
    {
        private readonly bool staff;
        private DataRowView editing;
        public EntryLedger(bool employees)
        {
            InitializeComponent();
            staff = employees;
            if (staff && !Session.IsAdministrator && Session.Role != "MANAGER") throw new UnauthorizedAccessException("دسترسی مدیر لازم است.");
            StaffFields.Visibility = staff ? Visibility.Visible : Visibility.Collapsed;
            FinancialFields.Visibility = staff ? Visibility.Collapsed : Visibility.Visible;
            Rows.Columns[3].Visibility = FinancialFields.Visibility;
            TitleText.Text = staff ? "دفتر کارکنان" : "دفتر ثبت تراکنش بانکی";
            if (staff)
                using (var c = Database.Open())
                using (var cmd = new SQLiteCommand("CREATE TABLE IF NOT EXISTS StaffDirectory(Id INTEGER PRIMARY KEY, Code TEXT UNIQUE NOT NULL, Name TEXT NOT NULL, Notes TEXT NOT NULL, Active INTEGER NOT NULL DEFAULT 1, Revision INTEGER NOT NULL DEFAULT 1)", c)) cmd.ExecuteNonQuery();
            else Party.ItemsSource = Database.GetParties();
            RefreshRows();
        }
        private void RefreshRows()
        {
            string sql = staff ? "SELECT Id,Code,Name,Notes,NULL AS Amount,NULL AS PartyId,'فعال' AS Status,Revision,1 AS CanEdit FROM StaffDirectory WHERE Active=1 ORDER BY Id DESC" :
                "SELECT d.Id,d.DocumentNo AS Code,p.Name,d.Notes,d.AmountRial AS Amount,d.PartyId,d.Status,0 AS Revision,(d.Status='REVIEW' AND (d.CreatedBy=@u OR @manager=1)) AS CanEdit FROM Documents d LEFT JOIN Parties p ON p.Id=d.PartyId WHERE d.DocumentType='BANK' ORDER BY d.Id DESC";
            using (var c = Database.Open()) using (var cmd = new SQLiteCommand(sql,c)) {
                cmd.Parameters.AddWithValue("@u",Session.UserId); cmd.Parameters.AddWithValue("@manager",Session.IsAdministrator || Session.Role=="MANAGER" ? 1 : 0);
                using (var r = cmd.ExecuteReader()) { var data = new DataTable(); data.Load(r); Rows.ItemsSource=data.DefaultView; }
            }
        }
        private void AddParty(object s,RoutedEventArgs e)
        {
            var dialog = new PartyQuickAddWindow { Owner=Window.GetWindow(this) };
            if (dialog.ShowDialog()!=true) return;
            Party.ItemsSource=Database.GetParties();
            foreach (Mazandasht.Desktop.Models.PartyRow row in Party.Items) if(row.Code==dialog.CreatedCode) { Party.SelectedValue=row.Id; break; }
        }
        private void ClearEntry(object s,RoutedEventArgs e) { editing=null; Code.Clear(); FullName.Clear(); Amount.Clear(); Notes.Clear(); Party.SelectedIndex=-1; SaveButton.Content="✓ ثبت"; }
        private void Fill(object sender,bool edit) {
            var row=(DataRowView)((Button)sender).DataContext;
            editing=edit?row:null; Code.Text=staff&&edit?Convert.ToString(row["Code"]):""; FullName.Text=Convert.ToString(row["Name"]); Notes.Text=Convert.ToString(row["Notes"]);
            Amount.Text=Convert.ToString(row["Amount"]); Party.SelectedValue=row["PartyId"]; SaveButton.Content=edit?"✓ ثبت اصلاح":"✓ ثبت";
        }
        private void Edit(object s,RoutedEventArgs e) { Fill(s,true); }
        private void Duplicate(object s,RoutedEventArgs e) { Fill(s,false); }
        private void Remove(object s,RoutedEventArgs e) {
            if(MessageBox.Show("ردیف انتخاب‌شده کنار گذاشته شود؟","تأیید",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            Persist((DataRowView)((Button)s).DataContext,true);
        }
        private void Save(object s,RoutedEventArgs e) { Persist(editing,false); }
        private void Persist(DataRowView original,bool remove) {
            try {
                long amount=0;
                if(!remove && staff && (Code.Text.Trim()==""||FullName.Text.Trim()=="")) throw new ArgumentException("کد و نام کارمند را وارد کنید.");
                string digits=Amount.Text.Trim().Replace("٬","").Replace(",","");
                for(int i=0;i<10;i++) digits=digits.Replace("۰۱۲۳۴۵۶۷۸۹"[i],(char)('0'+i)).Replace("٠١٢٣٤٥٦٧٨٩"[i],(char)('0'+i));
                if(!remove && !staff && (!long.TryParse(digits,out amount)||amount<=0||Party.SelectedValue==null)) throw new ArgumentException("طرف حساب و مبلغ مثبت لازم است.");
                if(!staff && original==null) DocumentService.CreateReviewDocument("BANK",DateTime.Now,Convert.ToInt32(Party.SelectedValue),amount,Notes.Text.Trim());
                else using(var c=Database.Open()) using(var tx=c.BeginTransaction()) {
                    string sql;
                    if(staff) sql=original==null?"INSERT INTO StaffDirectory(Code,Name,Notes) VALUES(@code,@name,@notes)":
                        (remove?"UPDATE StaffDirectory SET Active=0,Revision=Revision+1":"UPDATE StaffDirectory SET Code=@code,Name=@name,Notes=@notes,Revision=Revision+1")+" WHERE Id=@id AND Active=1 AND Revision=@rev";
                    else sql=(remove?"UPDATE Documents SET Status='CANCELLED'":"UPDATE Documents SET PartyId=@party,AmountRial=@amount,Notes=@notes")+" WHERE Id=@id AND DocumentType='BANK' AND Status='REVIEW' AND (CreatedBy=@u OR @manager=1) AND PartyId IS @oldParty AND AmountRial=@oldAmount AND Notes IS @oldNotes";
                    using(var cmd=new SQLiteCommand(sql,c,tx)){
                        cmd.Parameters.AddWithValue("@id",original==null?0:original["Id"]);cmd.Parameters.AddWithValue("@rev",original==null?0:original["Revision"]);
                        cmd.Parameters.AddWithValue("@code",Code.Text.Trim());cmd.Parameters.AddWithValue("@name",FullName.Text.Trim());cmd.Parameters.AddWithValue("@notes",Notes.Text.Trim());
                        cmd.Parameters.AddWithValue("@party",Party.SelectedValue??DBNull.Value);cmd.Parameters.AddWithValue("@amount",amount);
                        cmd.Parameters.AddWithValue("@oldParty",original==null?DBNull.Value:original["PartyId"]);cmd.Parameters.AddWithValue("@oldAmount",original==null?DBNull.Value:original["Amount"]);cmd.Parameters.AddWithValue("@oldNotes",original==null?DBNull.Value:original["Notes"]);
                        cmd.Parameters.AddWithValue("@u",Session.UserId);cmd.Parameters.AddWithValue("@manager",Session.IsAdministrator||Session.Role=="MANAGER"?1:0);
                        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("ردیف تغییر کرده یا قابل اصلاح نیست.");
                    }
                    using(var audit=new SQLiteCommand("INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details) VALUES(@u,@a,@t,@id,@at,@d)",c,tx)){
                        audit.Parameters.AddWithValue("@u",Session.UserId);audit.Parameters.AddWithValue("@a",remove?"CANCEL":original==null?"CREATE":"EDIT");
                        audit.Parameters.AddWithValue("@t",staff?"StaffDirectory":"Document");audit.Parameters.AddWithValue("@id",original==null?(object)c.LastInsertRowId:original["Id"]);
                        audit.Parameters.AddWithValue("@at",DateTime.Now.ToString("o"));audit.Parameters.AddWithValue("@d",original==null?"":Convert.ToString(original["Notes"]));audit.ExecuteNonQuery();
                    } tx.Commit();
                }
                ClearEntry(null,null);RefreshRows();Feedback.Text="تغییر ثبت شد.";
            } catch(Exception ex){Feedback.Text=ex.Message;}
        }
    }
}