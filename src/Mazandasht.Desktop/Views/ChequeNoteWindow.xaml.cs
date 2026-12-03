using System.Windows;
namespace Mazandasht.Desktop.Views
{
 public partial class ChequeNoteWindow : Window
 {
  public string Note { get; private set; }
  public ChequeNoteWindow(string title,string hint){InitializeComponent();TitleText.Text=title;HintText.Text=hint;}
  private void Ok_Click(object sender,RoutedEventArgs e){if(string.IsNullOrWhiteSpace(ReasonBox.Text)){ErrorText.Text="ثبت توضیحات الزامی است.";return;}Note=ReasonBox.Text.Trim();DialogResult=true;}
  private void Cancel_Click(object sender,RoutedEventArgs e){DialogResult=false;}
 }
}