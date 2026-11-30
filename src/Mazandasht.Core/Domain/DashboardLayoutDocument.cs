using System;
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
        public int WidthPx { get; set; }
        /// <summary>Reference canvas height in design pixels.</summary>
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
        /// <summary>Widget width in reference pixels.</summary>
        public int Width { get; set; }
        /// <summary>Widget height in reference pixels.</summary>
        public int Height { get; set; }
        /// <summary>Draw order; larger values render above smaller values.</summary>
        public int ZIndex { get; set; }
        /// <summary>Optional shared group identifier for related widgets.</summary>
        public string GroupId { get; set; }
        /// <summary>Whether the widget is visible on the published canvas.</summary>
        public bool IsVisible { get; set; }
        /// <summary>Whether editing gestures are disabled for this widget.</summary>
        public bool IsLocked { get; set; }

        public DashboardWidgetPlacement()
        {
            IsVisible = true;
        }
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
        /// <summary>Seven-day net-weight trend rendered as a line chart.</summary>
        public const string WeighTrendLineSevenDays = "ops.weigh-trend-line-7d";
        /// <summary>Seven-day net-weight trend rendered as a column chart.</summary>
        public const string WeighTrendColumnSevenDays = "ops.weigh-trend-column-7d";
        /// <summary>Aggregate document-status distribution; no party details.</summary>
        public const string DocumentStatusDonut = "ops.document-status-donut";
        /// <summary>Read-only recent weigh tickets; MANAGEMENT profile only.</summary>
        public const string RecentWeighTicketsTable = "ops.recent-weigh-tickets-table";
    }

    /// <summary>Builds explicit, data-source-backed layout templates without creating operational data.</summary>
    public static class DashboardLayoutTemplateFactory
    {
        public static DashboardLayoutDocument Create(string templateId, DashboardLayoutDocument current)
        {
            if (current == null) throw new System.ArgumentNullException(nameof(current));
            var layout = new DashboardLayoutDocument
            {
                SchemaVersion = DashboardLayoutValidator.CurrentSchemaVersion,
                LayoutId = current.LayoutId,
                DisplayKey = current.DisplayKey,
                PageId = current.PageId,
                PrivacyProfile = current.PrivacyProfile,
                WidthPx = current.WidthPx,
                HeightPx = current.HeightPx,
                GridStepX = current.GridStepX,
                GridStepY = current.GridStepY,
                SnapEnabled = current.SnapEnabled,
                PreventOverlap = current.PreventOverlap
            };

            int width = layout.WidthPx;
            int height = layout.HeightPx;
            int margin = Math.Max(24, Math.Min(40, width / 32));
            int gap = Math.Max(12, Math.Min(24, width / 80));
            int kpiHeight = Math.Max(120, Math.Min(170, height / 7));
            int chartY = margin + kpiHeight + gap * 2;
            int chartHeight = height - chartY - margin;

            if (layout.PageId == "ops")
            {
                if (templateId == "ops.operational" || templateId == "ops.tvwall" || templateId == "ops.management")
                {
                    if (templateId == "ops.management"
                        && !string.Equals(layout.PrivacyProfile, "MANAGEMENT", System.StringComparison.OrdinalIgnoreCase))
                        throw new System.UnauthorizedAccessException("قالب مدیریتی فقط در پروفایل MANAGEMENT قابل استفاده است.");
                    if (templateId == "ops.management" && (width < 1200 || height < 850))
                        throw new System.InvalidOperationException("قالب مدیریتی برای چیدمان خوانا به حداقل 1200×850 پیکسل نیاز دارد.");

                    int count = templateId == "ops.tvwall" ? 3 : 4;
                    int cardWidth = (width - (2 * margin) - ((count - 1) * gap)) / count;
                    string[] kpis = templateId == "ops.tvwall"
                        ? new[] { DashboardWidgetTypes.PendingDocuments, DashboardWidgetTypes.WeighTicketsToday, DashboardWidgetTypes.NetWeightToday }
                        : new[] { DashboardWidgetTypes.PendingDocuments, DashboardWidgetTypes.WeighTicketsToday, DashboardWidgetTypes.NetWeightToday, DashboardWidgetTypes.ActiveParties };
                    for (int i = 0; i < kpis.Length; i++)
                        Add(layout, kpis[i], margin + i * (cardWidth + gap), margin, cardWidth, kpiHeight, i + 1);

                    if (templateId == "ops.operational")
                    {
                        Add(layout, DashboardWidgetTypes.WeighTrendColumnSevenDays, margin, chartY,
                            width - 2 * margin, chartHeight, 10);
                    }
                    else if (templateId == "ops.tvwall")
                    {
                        Add(layout, DashboardWidgetTypes.WeighTrendLineSevenDays, margin, chartY,
                            width - 2 * margin, chartHeight, 10);
                    }
                    else
                    {
                        int chartGap = gap;
                        int chartWidth = (int)((width - 2 * margin - chartGap) * 0.60);
                        int donutWidth = width - 2 * margin - chartGap - chartWidth;
                        int chartHeightTop = Math.Max(220, Math.Min(330, (height - 2 * margin) / 3));
                        Add(layout, DashboardWidgetTypes.WeighTrendLineSevenDays, margin, chartY, chartWidth, chartHeightTop, 10);
                        Add(layout, DashboardWidgetTypes.DocumentStatusDonut, margin + chartWidth + chartGap, chartY, donutWidth, chartHeightTop, 11);
                        int tableY = chartY + chartHeightTop + gap;
                        Add(layout, DashboardWidgetTypes.RecentWeighTicketsTable, margin, tableY,
                            width - 2 * margin, height - tableY - margin, 12);
                    }
                }
                else throw new System.ArgumentException("شناسه قالب برای صفحه عملیات معتبر نیست.", nameof(templateId));
            }
            else if (layout.PageId == "market" && templateId == "market.tvwall")
            {
                Add(layout, DashboardWidgetTypes.MarketQuotes, margin, margin,
                    width - 2 * margin, height - 2 * margin, 1);
            }
            else throw new System.ArgumentException("برای این صفحه قالبی با منبع داده واقعی تعریف نشده است.", nameof(templateId));

            var errors = DashboardLayoutValidator.Validate(layout);
            if (errors.Count > 0) throw new System.InvalidOperationException(string.Join(System.Environment.NewLine, errors));
            return layout;
        }

        private static void Add(DashboardLayoutDocument layout, string type, int x, int y, int width, int height, int z)
        {
            layout.Widgets.Add(new DashboardWidgetPlacement
            {
                Id = System.Guid.NewGuid().ToString("N"),
                Type = type,
                X = x, Y = y,
                Width = width, Height = height,
                ZIndex = z,
                IsVisible = true
            });
        }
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
