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

            if (pageId == "ops")
            {
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "pending-documents", Type = DashboardWidgetTypes.PendingDocuments, X = 40, Y = 40, Width = 420, Height = 170, ZIndex = 1 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "weigh-tickets-today", Type = DashboardWidgetTypes.WeighTicketsToday, X = 510, Y = 40, Width = 420, Height = 170, ZIndex = 2 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "net-weight-today", Type = DashboardWidgetTypes.NetWeightToday, X = 980, Y = 40, Width = 420, Height = 170, ZIndex = 3 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "active-parties", Type = DashboardWidgetTypes.ActiveParties, X = 1450, Y = 40, Width = 420, Height = 170, ZIndex = 4 });
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "weigh-trend-7d", Type = DashboardWidgetTypes.WeighTrendSevenDays, X = 40, Y = 250, Width = 1830, Height = 780, ZIndex = 5 });
            }
            else if (pageId == "market")
            {
                layout.Widgets.Add(new DashboardWidgetPlacement { Id = "market-quotes", Type = DashboardWidgetTypes.MarketQuotes, X = 40, Y = 40, Width = 1830, Height = 990, ZIndex = 1 });
            }

            return layout;
        }
    }
}
