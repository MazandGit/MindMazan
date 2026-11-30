using System.Collections.Generic;

namespace Mazandasht.Core.Domain
{
    /// <summary>Versioned, display-specific dashboard layout document stored in local SQLite.</summary>
    public sealed class DashboardLayoutDocument
    {
        /// <summary>Serialized layout schema version; currently version 1.</summary>
        public int SchemaVersion { get; set; }
        /// <summary>Stable logical identifier for this layout.</summary>
        public string LayoutId { get; set; }
        /// <summary>Target monitor key: PRIMARY or SECONDARY.</summary>
        public string DisplayKey { get; set; }
        /// <summary>Target TV Wall page identifier.</summary>
        public string PageId { get; set; }
        /// <summary>PUBLIC or MANAGEMENT privacy profile.</summary>
        public string PrivacyProfile { get; set; }
        /// <summary>Reference canvas width in design pixels.</summary>
        /// <summary>Widget width in reference pixels.</summary>
        public int WidthPx { get; set; }
        /// <summary>Reference canvas height in design pixels.</summary>
        /// <summary>Widget height in reference pixels.</summary>
        public int HeightPx { get; set; }
        /// <summary>Horizontal grid step in reference pixels.</summary>
        public int GridStepX { get; set; }
        /// <summary>Vertical grid step in reference pixels.</summary>
        public int GridStepY { get; set; }
        /// <summary>Whether widget movement and resizing snap to the grid.</summary>
        public bool SnapEnabled { get; set; }
        /// <summary>Whether intersecting widget bounds are rejected.</summary>
        public bool PreventOverlap { get; set; }
        /// <summary>Widget placements in this canvas.</summary>
        public List<DashboardWidgetPlacement> Widgets { get; set; }

        /// <summary>Creates an unversioned document with safe default grid settings.</summary>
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

    /// <summary>Pixel geometry and registry type for one dashboard widget.</summary>
    public sealed class DashboardWidgetPlacement
    {
        /// <summary>Unique placement identifier within the layout.</summary>
        public string Id { get; set; }
        /// <summary>Allow-listed widget registry type identifier.</summary>
        public string Type { get; set; }
        /// <summary>Left coordinate in reference pixels.</summary>
        public int X { get; set; }
        /// <summary>Top coordinate in reference pixels.</summary>
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>Draw order; larger values render above smaller values.</summary>
        public int ZIndex { get; set; }
    }

    /// <summary>Stable allow-listed widget registry identifiers.</summary>
    public static class DashboardWidgetTypes
    {
        /// <summary>Count of documents awaiting manager review.</summary>
        public const string PendingDocuments = "ops.pending-documents";
        /// <summary>Count of weighbridge tickets recorded today.</summary>
        public const string WeighTicketsToday = "ops.weigh-tickets-today";
        /// <summary>Net weighbridge weight recorded today, including REVIEW documents.</summary>
        public const string NetWeightToday = "ops.net-weight-today";
        /// <summary>Count of active parties in the local master data.</summary>
        public const string ActiveParties = "ops.active-parties";
        /// <summary>Seven-day net-weight trend from real weighbridge tickets.</summary>
        public const string WeighTrendSevenDays = "ops.weigh-trend-7d";
        /// <summary>Cached, informational market quotes from enabled providers.</summary>
        public const string MarketQuotes = "market.quotes";
    }

    /// <summary>Creates safe starter layouts without inserting operational records.</summary>
    public static class DashboardLayoutFactory
    {
        /// <summary>Creates a default layout sized for the requested display, page and privacy profile.</summary>
        /// <param name="displayKey">PRIMARY or SECONDARY.</param>
        /// <param name="pageId">Registered TV Wall page identifier.</param>
        /// <param name="privacyProfile">PUBLIC or MANAGEMENT.</param>
        /// <param name="widthPx">Reference canvas width.</param>
        /// <param name="heightPx">Reference canvas height.</param>
        /// <returns>A new layout with real-data widget types only.</returns>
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
