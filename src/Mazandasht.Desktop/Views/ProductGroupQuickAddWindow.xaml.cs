using System;
using System.Windows;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class ProductGroupQuickAddWindow : Window
    {
        public string CreatedCode { get; private set; }
        public ProductGroupQuickAddWindow()
        {
            InitializeComponent();
            ParentBox.ItemsSource = MasterDataService.GetProductGroups();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int? parentId = ParentBox.SelectedValue == null ? (int?)null : Convert.ToInt32(ParentBox.SelectedValue);
                CreatedCode = MasterDataService.CreateProductGroup(NameBox.Text, parentId);
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
