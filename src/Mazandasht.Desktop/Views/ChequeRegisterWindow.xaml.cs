using System;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;
namespace Mazandasht.Desktop.Views
{
 public partial class ChequeRegisterWindow : DeskPage
 {
  public ChequeRegisterWindow()
  {
   if(!(Session.IsAdministrator||string.Equals(Session.Role,"MANAGER",StringComparison.OrdinalIgnoreCase)))throw new UnauthorizedAccessException("دفتر چک‌ها فقط برای مدیر مجاز است.");
   InitializeComponent();LoadRows();
  }
  private static string SelectedTag(ComboBox b){var i=b.SelectedItem as ComboBoxItem;return i==null?"":Convert.ToString(i.Tag);}
  private void LoadRows(){try{ChequeGrid.ItemsSource=ChequeService.GetRegister(SelectedTag(DirectionFilter),SelectedTag(StatusFilter));}catch(Exception ex){MessageBox.Show(ex.Message,"خطای دفتر چک",MessageBoxButton.OK,MessageBoxImage.Error);}}
  private ChequeRegisterRow Selected(){var r=ChequeGrid.SelectedItem as ChequeRegisterRow;if(r==null)throw new InvalidOperationException("ابتدا یک چک را انتخاب کنید.");return r;}
  private string AskNote(string title,string hint){var d=new ChequeNoteWindow(title,hint){Owner = Window.GetWindow(this)};return d.ShowDialog()==true?d.Note:null;}
  private void Filter_Changed(object s,SelectionChangedEventArgs e){if(ChequeGrid!=null)LoadRows();}
  private void Refresh_Click(object s,RoutedEventArgs e){LoadRows();}
  private void Deposit_Click(object s,RoutedEventArgs e){try{var r=Selected();var n=AskNote("واگذاری چک به بانک","شماره پیگیری یا توضیح واگذاری را وارد کنید.");if(n==null)return;ChequeService.MarkDeposited(r.Id,n);LoadRows();}catch(Exception ex){MessageBox.Show(ex.Message,"واگذاری چک",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  private void Endorse_Click(object s,RoutedEventArgs e){try{var r=Selected();var n=AskNote("ظهرنویسی چک","نام شخص مقصد و علت ظهرنویسی را وارد کنید.");if(n==null)return;ChequeService.MarkEndorsed(r.Id,n);LoadRows();}catch(Exception ex){MessageBox.Show(ex.Message,"ظهرنویسی چک",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  private void Clear_Click(object s,RoutedEventArgs e){try{var r=Selected();var n=AskNote("ثبت پاس / وصول","شماره پیگیری بانک یا توضیح وصول را وارد کنید.");if(n==null)return;ChequeService.MarkCleared(r.Id,n);LoadRows();}catch(Exception ex){MessageBox.Show(ex.Message,"وصول چک",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  private void Bounce_Click(object s,RoutedEventArgs e){try{var r=Selected();var n=AskNote("ثبت برگشت چک","علت برگشت چک را وارد کنید.");if(n==null)return;if(MessageBox.Show("از ثبت برگشت این چک و بازگشایی مانده فاکتورهای مرتبط مطمئن هستید؟","تأیید برگشت چک",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;ChequeService.MarkBounced(r.Id,n);LoadRows();}catch(Exception ex){MessageBox.Show(ex.Message,"برگشت چک",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  private void Close_Click(object s,RoutedEventArgs e){Close();}
 }
}