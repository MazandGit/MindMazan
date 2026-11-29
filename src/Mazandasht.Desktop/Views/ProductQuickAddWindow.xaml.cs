using System;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public partial class ProductQuickAddWindow : Window
    {
        public string CreatedCode { get; private set; }
        public ProductQuickAddWindow()
        {
            InitializeComponent();
            LoadGroups();
            UnitBox.SelectedIndex = 0;
        }

        private void LoadGroups()
        {
            GroupBox.ItemsSource = MasterDataService.GetProductGroups();
            if (GroupBox.Items.Count > 0) GroupBox.SelectedIndex = 0;
        }

        private void AddGroup_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ProductGroupQuickAddWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                LoadGroups();
                foreach (var item in GroupBox.Items)
                {
                    var row = item as Mazandasht.Desktop.Models.CatalogRow;
                    if (row != null && row.Code == dialog.CreatedCode) { GroupBox.SelectedValue = row.Id; break; }
                }
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (GroupBox.SelectedValue == null) throw new InvalidOperationException("ابتدا گروه محصول را تعریف یا انتخاب کنید.");
                var unit = UnitBox.SelectedItem as ComboBoxItem;
                if (unit == null) throw new InvalidOperationException("واحد پایه را انتخاب کنید.");
                CreatedCode = MasterDataService.CreateProduct(NameBox.Text, Convert.ToInt32(GroupBox.SelectedValue), Convert.ToString(unit.Tag));
                DialogResult = true;
            }
            catch (Exception ex) { ErrorText.Text = ex.Message; }
        }
    }
}
