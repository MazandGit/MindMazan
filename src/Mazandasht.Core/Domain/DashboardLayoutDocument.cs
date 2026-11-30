using System.Collections.Generic;

namespace Mazandasht.Core.Domain
{
    public sealed class DashboardLayoutDocument
    {
        public int SchemaVersion { get; set; }
        public string LayoutId { get; set; }
        public string DisplayKey { get; set; }
        public string PageId { get; set; }
        public string PrivacyProfile { get; set; }
        public int WidthPx { get; set; }
        public int HeightPx { get; set; }
        public int GridStepX { get; set; }
        public int GridStepY { get; set; }
        public bool SnapEnabled { get; set; }
        public bool PreventOverlap { get; set; }
        public List<DashboardWidgetPlacement> Widgets { get; set; }

        public DashboardLayoutDocument()
        {
            SchemaVersion = 0;
            GridStepX = 20;
            GridStepY = 20;
            SnapEnabled = true;
            PreventOverlap = true;
            Widgets = new List<DashboardWidgetPlacement>();
        }
    }

    public sealed class DashboardWidgetPlacement
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int ZIndex { get; set; }
    }

    public static class DashboardWidgetTypes
    {
        public const string PendingDocuments = "ops.pending-documents";
        public const string WeighTicketsToday = "ops.weigh-tickets-today";
        public const string NetWeightToday = "ops.net-weight-today";
        public const string ActiveParties = "ops.active-parties";
        public const string WeighTrendSevenDays = "ops.weigh-trend-7d";
        public const string MarketQuotes = "market.quotes";
    }

    public static class DashboardLayoutFactory
    {
        public static DashboardLayoutDocument CreateDefault(string displayKey, string pageId,
            string privacyProfile, int widthPx, int heightPx)
        {
            var layout = new DashboardLayoutDocument
            {
                SchemaVersion = DashboardLayoutValidator.CurrentSchemaVersion,
                LayoutId = displayKey + "-" + pageId + "-" + privacyProfile,
                DisplayKey = displayKey,
                PageId = pageId,
                PrivacyProfile = privacyProfile,
                WidthPx = widthPx,
                HeightPx = heightPx,
                GridStepX = 20,
                GridStepY = 20,
                SnapEnabled = true,
                PreventOverlap = true
            };

            if (widthPx < DashboardLayoutValidator.MinimumWidth || heightPx < DashboardLayoutValidator.MinimumHeight)
                throw new System.ArgumentOutOfRangeException("widthPx", "ابعاد مرجع برای ایجاد چیدمان کافی نیست.");

            int margin = 40;
            int gap = 20;
            if (pageId == "ops")
            {
                int widgetWidth = ((widthPx - (2 * margin) - (3 * gap)) / 4 / 20) * 20;
                widgetWidth = System.Math.Max(DashboardLayoutValidator.MinimumWidgetWidth, widgetWidth);
                int widgetHeight = System.Math.Max(120, System.Math.Min(160, ((heightPx - 3 * margin) / 5 / 20) * 20));
                int chartY = margin + widgetHeight + 40;
                int chartHeight = heightPx - chartY - margin;
                int[] x = { margin, margin + widgetWidth + gap, margin + 2 * (widgetWidth + gap), margin + 3 * (widgetWidth + gap) };
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "pending-documents", Type = DashboardWidgetTypes.PendingDocuments, X = x[0], Y = margin, Width = widgetWidth, Height = widgetHeight, ZIndex = 1 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "weigh-tickets-today", Type = DashboardWidgetTypes.WeighTicketsToday, X = x[1], Y = margin, Width = widgetWidth, Height = widgetHeight, ZIndex = 2 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "net-weight-today", Type = DashboardWidgetTypes.NetWeightToday, X = x[2], Y = margin, Width = widgetWidth, Height = widgetHeight, ZIndex = 3 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "active-parties", Type = DashboardWidgetTypes.ActiveParties, X = x[3], Y = margin, Width = widgetWidth, Height = widgetHeight, ZIndex = 4 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "weigh-trend-7d", Type = DashboardWidgetTypes.WeighTrendSevenDays, X = margin, Y = chartY, Width = widthPx - (2 * margin), Height = chartHeight, ZIndex = 5 });
            }
            else if (pageId == "market")
            {
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "market-quotes", Type = DashboardWidgetTypes.MarketQuotes, X = margin, Y = margin, Width = widthPx - (2 * margin), Height = heightPx - (2 * margin), ZIndex = 1 });
            }
            return layout;
        }
    }
}
