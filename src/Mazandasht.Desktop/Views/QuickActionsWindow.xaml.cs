using System.Windows;

namespace Mazandasht.Desktop.Views
{
    public partial class QuickActionsWindow : Window
    {
        public string SelectedAction { get; private set; }
        public QuickActionsWindow() { InitializeComponent(); }
        private void Party_Click(object sender, RoutedEventArgs e) { SelectedAction = "PARTY"; DialogResult = true; }
        private void Product_Click(object sender, RoutedEventArgs e) { SelectedAction = "PRODUCT"; DialogResult = true; }
        private void Weigh_Click(object sender, RoutedEventArgs e) { SelectedAction = "WEIGH"; DialogResult = true; }
        private void Purchase_Click(object sender, RoutedEventArgs e) { SelectedAction = "PURCHASE"; DialogResult = true; }
        private void Sales_Click(object sender, RoutedEventArgs e) { SelectedAction = "SALES"; DialogResult = true; }
        private void Cheques_Click(object sender, RoutedEventArgs e) { SelectedAction = "CHEQUES"; DialogResult = true; }
        private void Document_Click(object sender, RoutedEventArgs e) { SelectedAction = "DOCUMENT"; DialogResult = true; }
    }
}
