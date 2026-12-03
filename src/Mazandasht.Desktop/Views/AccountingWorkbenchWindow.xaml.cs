using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Mazandasht.Desktop.Services;

namespace Mazandasht.Desktop.Views
{
    public sealed class PostingRuleEditorRow
    {
        public int LineNo { get; set; }
        public string AccountSource { get; set; }
        public int? AccountId { get; set; }
        public string Side { get; set; }
        public string AmountSource { get; set; }
        public decimal Multiplier { get; set; }
        public bool RequiresParty { get; set; }
        public string CostCenterCode { get; set; }
        public string MemoTemplate { get; set; }
    }

    public partial class AccountingWorkbenchWindow : UserControl
    {
        public event EventHandler RequestClose;
        public event EventHandler FinanceRequested;
        public event EventHandler DataChanged;

        private readonly ObservableCollection<PostingRuleEditorRow> _ruleLines = new ObservableCollection<PostingRuleEditorRow>();
        private IList<AccountOption> _accounts = new List<AccountOption>();
        private int _draftRuleId;

        public AccountingWorkbenchWindow()
        {
            InitializeComponent();
            FromDateBox.SelectedDate = DateTime.Today.AddDays(-30);
            ToDateBox.SelectedDate = DateTime.Today;
            AccountTypeBox.SelectedIndex = 0;
            NormalSideBox.SelectedIndex = 0;
            CostCenterTypeBox.SelectedIndex = 0;
            RuleLinesGrid.ItemsSource = _ruleLines;
            LoadRuleTypes();
            LoadAccounts();
            RefreshCostCenterData();
            RefreshUnposted();
        }

        private void LoadRuleTypes()
        {
            RuleTypeBox.Items.Clear();
            foreach (string type in PostingRuleAdminService.GetSupportedDocumentTypes())
                RuleTypeBox.Items.Add(new ComboBoxItem { Content = type, Tag = type });
            if (RuleTypeBox.Items.Count > 0) RuleTypeBox.SelectedIndex = 0;
        }

        private void LoadAccounts()
        {
            _accounts = PostingRuleAdminService.GetPostableAccounts();
            var accountColumn = RuleLinesGrid.Columns[2] as DataGridComboBoxColumn;
            if (accountColumn != null) accountColumn.ItemsSource = _accounts;
            var accountSourceColumn = RuleLinesGrid.Columns[1] as DataGridComboBoxColumn;
            if (accountSourceColumn != null) accountSourceColumn.ItemsSource = new[] { "FIXED", "EXPENSE_CATEGORY" };
            var sideColumn = RuleLinesGrid.Columns[3] as DataGridComboBoxColumn;
            if (sideColumn != null) sideColumn.ItemsSource = new[] { "DEBIT", "CREDIT" };
            var amountColumn = RuleLinesGrid.Columns[4] as DataGridComboBoxColumn;
            if (amountColumn != null) amountColumn.ItemsSource = PostingRuleAdminService.GetSupportedAmountSources();
            ExpenseCategoryAccountBox.ItemsSource = _accounts;
            if (_accounts.Count > 0 && ExpenseCategoryAccountBox.SelectedIndex < 0)
                ExpenseCategoryAccountBox.SelectedIndex = 0;
        }

        private void RefreshCostCenterData()
        {
            var centers = CostCenterService.GetActiveCostCenters().ToList();
            var filterCenters = new List<CostCenterOption> {
                new CostCenterOption { Id=0, Code="", Title="همه مراکز هزینه", CostCenterType="" }
            };
            filterCenters.AddRange(centers);
            CostCenterFilterBox.ItemsSource = filterCenters;
            CostCenterFilterBox.SelectedIndex = 0;

            CostCentersGrid.ItemsSource = centers;
            WorkGroupMappingGrid.ItemsSource = CostCenterService.GetWorkGroupMappings();
            ExpenseCategoryMappingGrid.ItemsSource = CostCenterService.GetExpenseCategoryMappings();
            WorkGroupBox.ItemsSource = CostCenterService.GetWorkGroupMappings();
            WorkGroupCostCenterBox.ItemsSource = centers;
            ExpenseCategoryMapBox.ItemsSource = CostCenterService.GetExpenseCategoryMappings();
            if (centers.Count > 0 && WorkGroupCostCenterBox.SelectedIndex < 0)
                WorkGroupCostCenterBox.SelectedIndex = 0;
        }

        private void RefreshUnposted_Click(object sender, RoutedEventArgs e)
        {
            try { RefreshUnposted(); } catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void RefreshUnposted()
        {
            UnpostedGrid.ItemsSource = AccountingPostingService.GetApprovedUnposted();
        }

        private void CreateAccount_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string type = ((ComboBoxItem)AccountTypeBox.SelectedItem).Tag.ToString();
                string side = ((ComboBoxItem)NormalSideBox.SelectedItem).Tag.ToString();
                int id = PostingRuleAdminService.CreateAccount(AccountCodeBox.Text, AccountTitleBox.Text, type, side);
                LoadAccounts();
                StatusText.Text = "حساب با شناسه " + id + " تعریف شد.";
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void AddRuleLine_Click(object sender, RoutedEventArgs e)
        {
            _ruleLines.Add(new PostingRuleEditorRow {
                LineNo = _ruleLines.Count + 1,
                AccountSource = "FIXED",
                Side = _ruleLines.Count % 2 == 0 ? "DEBIT" : "CREDIT",
                AmountSource = "DOCUMENT_AMOUNT",
                Multiplier = 1m,
                RequiresParty = true,
                MemoTemplate = ""
            });
        }

        private void RemoveRuleLine_Click(object sender, RoutedEventArgs e)
        {
            var selected = RuleLinesGrid.SelectedItem as PostingRuleEditorRow;
            if (selected == null) { RuleStatusText.Text = "ابتدا خط موردنظر را انتخاب کنید."; return; }
            _ruleLines.Remove(selected);
            for (int i = 0; i < _ruleLines.Count; i++) _ruleLines[i].LineNo = i + 1;
            RuleLinesGrid.Items.Refresh();
        }

        private void SaveRuleDraft_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RuleLinesGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                RuleLinesGrid.CommitEdit(DataGridEditingUnit.Row, true);
                if (RuleTypeBox.SelectedItem == null) throw new InvalidOperationException("نوع سند را انتخاب کنید.");
                if (_ruleLines.Count < 2) throw new InvalidOperationException("حداقل دو خط حسابداری اضافه کنید.");
                string sourceType = ((ComboBoxItem)RuleTypeBox.SelectedItem).Tag.ToString();
                var lines = _ruleLines.Select(x => new PostingRuleLineInput {
                    LineNo=x.LineNo, AccountSource=x.AccountSource, AccountId=x.AccountId,
                    Side=x.Side, AmountSource=x.AmountSource, Multiplier=x.Multiplier,
                    RequiresParty=x.RequiresParty, CostCenterCode=x.CostCenterCode, MemoTemplate=x.MemoTemplate
                }).ToList();
                _draftRuleId = PostingRuleAdminService.CreateRuleDraft(sourceType, RuleTitleBox.Text, lines, "Created from multi-line Rule Designer");
                RuleStatusText.Text = "پیش‌نویس قاعده با شناسه " + _draftRuleId + " ذخیره شد. برای اثرگذاری باید جداگانه تأیید و فعال شود.";
            }
            catch (Exception ex) { RuleStatusText.Text = ex.Message; }
        }

        private void ApproveRule_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_draftRuleId <= 0) throw new InvalidOperationException("ابتدا پیش‌نویس Rule را ذخیره کنید.");
                PostingRuleAdminService.ApproveAndActivateRule(_draftRuleId);
                RuleStatusText.Text = "قاعده نسخه‌دار تأیید و برای نوع سند انتخاب‌شده فعال شد.";
                _draftRuleId = 0;
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }
            catch (Exception ex) { RuleStatusText.Text = ex.Message; }
        }

        private void CreateCostCenter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string type = ((ComboBoxItem)CostCenterTypeBox.SelectedItem).Tag.ToString();
                int id = CostCenterService.Create(CostCenterCodeBox.Text, CostCenterTitleBox.Text, type, "");
                RefreshCostCenterData();
                StatusText.Text = "مرکز هزینه با شناسه " + id + " ایجاد شد.";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void AssignWorkGroupCostCenter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (WorkGroupBox.SelectedValue == null || WorkGroupCostCenterBox.SelectedValue == null)
                    throw new InvalidOperationException("گروه کاری و مرکز هزینه را انتخاب کنید.");
                CostCenterService.AssignWorkGroup(
                    Convert.ToInt32(WorkGroupBox.SelectedValue, CultureInfo.InvariantCulture),
                    Convert.ToString(WorkGroupCostCenterBox.SelectedValue, CultureInfo.InvariantCulture));
                RefreshCostCenterData();
                StatusText.Text = "مرکز هزینه گروه کاری ثبت شد.";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void AssignExpenseCategoryAccount_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ExpenseCategoryMapBox.SelectedValue == null || ExpenseCategoryAccountBox.SelectedValue == null)
                    throw new InvalidOperationException("سرفصل هزینه و حساب دفتر کل را انتخاب کنید.");
                CostCenterService.AssignExpenseCategoryAccount(
                    Convert.ToInt32(ExpenseCategoryMapBox.SelectedValue, CultureInfo.InvariantCulture),
                    Convert.ToString(ExpenseCategoryAccountBox.SelectedValue, CultureInfo.InvariantCulture));
                RefreshCostCenterData();
                StatusText.Text = "نگاشت سرفصل هزینه به حساب دفتر کل ذخیره شد.";
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void PostSelected_Click(object sender, RoutedEventArgs e)
        {
            var row = UnpostedGrid.SelectedItem as PendingDocumentRow;
            if (row == null) { StatusText.Text = "ابتدا سند را انتخاب کنید."; return; }
            if (MessageBox.Show("سند " + row.DocumentNo + " در دفتر کل قطعی شود؟", "Posting",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var result = AccountingPostingService.PostApprovedDocument(row.Id);
                StatusText.Text = "سند روزنامه " + result.EntryNo + " ثبت شد؛ بدهکار و بستانکار هر دو " +
                    result.DebitRial.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")) + " ریال.";
                RefreshUnposted();
                if (DataChanged != null) DataChanged(this, EventArgs.Empty);
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void LoadLedger_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string cost = CostCenterFilterBox.SelectedValue == null ? "" :
                    Convert.ToString(CostCenterFilterBox.SelectedValue, CultureInfo.InvariantCulture);
                LedgerGrid.ItemsSource = AccountingPostingService.GetGeneralLedger(
                    FromDateBox.SelectedDate ?? DateTime.Today.AddDays(-30),
                    ToDateBox.SelectedDate ?? DateTime.Today, AccountFilterBox.Text, cost);
            }
            catch (Exception ex) { StatusText.Text = ex.Message; }
        }

        private void Finance_Click(object sender, RoutedEventArgs e)
        {
            if (FinanceRequested != null) FinanceRequested(this, EventArgs.Empty);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (RequestClose != null) RequestClose(this, EventArgs.Empty);
        }
    }
}