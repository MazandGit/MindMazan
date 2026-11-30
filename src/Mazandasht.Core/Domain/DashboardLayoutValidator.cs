using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    /// <summary>Validates layout schema, widget registry, pixel bounds and collision policy.</summary>
    public static class DashboardLayoutValidator
    {
        /// <summary>Current persisted JSON schema version.</summary>
        public const int CurrentSchemaVersion = 2;
        /// <summary>Minimum supported reference canvas width.</summary>
        public const int MinimumWidth = 640;
        /// <summary>Minimum supported reference canvas height.</summary>
        public const int MinimumHeight = 480;
        /// <summary>Maximum supported canvas or widget dimension.</summary>
        public const int MaximumDimension = 16384;
        /// <summary>Minimum widget width.</summary>
        public const int MinimumWidgetWidth = 120;
        /// <summary>Minimum widget height.</summary>
        public const int MinimumWidgetHeight = 80;
        /// <summary>Maximum number of widgets allowed in one page layout.</summary>
        public const int MaximumWidgets = 50;

        private static readonly HashSet<string> AllowedPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ops", "sorting", "partner", "finance", "inventory", "cheques", "workforce", "rice", "market"
        };

        private static readonly HashSet<string> AllowedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            DashboardWidgetTypes.PendingDocuments,
            DashboardWidgetTypes.WeighTicketsToday,
            DashboardWidgetTypes.NetWeightToday,
            DashboardWidgetTypes.ActiveParties,
            DashboardWidgetTypes.WeighTrendSevenDays,
            DashboardWidgetTypes.MarketQuotes,
            DashboardWidgetTypes.WeighTrendLineSevenDays,
            DashboardWidgetTypes.WeighTrendColumnSevenDays,
            DashboardWidgetTypes.DocumentStatusDonut,
            DashboardWidgetTypes.RecentWeighTicketsTable
        };

        /// <summary>Returns whether a user may manage, save or publish dashboard layouts.</summary>
        public static bool CanManageLayouts(string role, bool isAdministrator)
        {
            return isAdministrator
                || string.Equals(role, "ADMIN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "DEVELOPER", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "MANAGER", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Checks role access to a PUBLIC or MANAGEMENT dashboard privacy profile.</summary>
        public static bool CanAccessPrivacyProfile(string privacyProfile, string role, bool isAdministrator)
        {
            if (string.Equals(privacyProfile, "PUBLIC", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(privacyProfile, "MANAGEMENT", StringComparison.OrdinalIgnoreCase))
                return CanManageLayouts(role, isAdministrator);
            return false;
        }

        /// <summary>Upgrades legacy schema zero documents and rejects future schemas.</summary>
        /// <param name="layout">Layout document to upgrade.</param>
        /// <returns>The upgraded document.</returns>
        public static DashboardLayoutDocument UpgradeSchema(DashboardLayoutDocument layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (layout.SchemaVersion > CurrentSchemaVersion)
                throw new InvalidOperationException("نسخه چیدمان از نسخه نرم‌افزار جدیدتر است و قابل ویرایش نیست.");
            if (layout.Widgets == null) layout.Widgets = new List<DashboardWidgetPlacement>();
            if (layout.SchemaVersion < 1) layout.SchemaVersion = 1;
            if (layout.SchemaVersion < 2)
            {
                foreach (var widget in layout.Widgets)
                {
                    if (widget == null) continue;
                    widget.IsVisible = true;
                    widget.IsLocked = false;
                    widget.GroupId = null;
                }
                layout.SchemaVersion = 2;
            }
            if (layout.GridStepX < 1) layout.GridStepX = 20;
            if (layout.GridStepY < 1) layout.GridStepY = 20;
            return layout;
        }

        /// <summary>Returns all validation errors for a layout; an empty list means valid.</summary>
        /// <param name="layout">Layout to validate.</param>
        /// <returns>Validation messages.</returns>
        public static IList<string> Validate(DashboardLayoutDocument layout)
        {
            var errors = new List<string>();
            if (layout == null)
            {
                errors.Add("چیدمان تعریف نشده است.");
                return errors;
            }

            if (layout.SchemaVersion != CurrentSchemaVersion)
                errors.Add("نسخه ساختار چیدمان پشتیبانی نمی‌شود.");
            if (string.IsNullOrWhiteSpace(layout.LayoutId)) errors.Add("شناسه چیدمان الزامی است.");
            if (!string.Equals(layout.DisplayKey, "PRIMARY", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(layout.DisplayKey, "SECONDARY", StringComparison.OrdinalIgnoreCase))
                errors.Add("شناسه نمایشگر معتبر نیست.");
            if (!AllowedPages.Contains(layout.PageId ?? "")) errors.Add("شناسه صفحه معتبر نیست.");
            if (!string.Equals(layout.PrivacyProfile, "PUBLIC", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(layout.PrivacyProfile, "MANAGEMENT", StringComparison.OrdinalIgnoreCase))
                errors.Add("پروفایل حریم خصوصی معتبر نیست.");

            if (layout.WidthPx < MinimumWidth || layout.WidthPx > MaximumDimension)
                errors.Add("عرض مرجع باید بین 640 و 16384 پیکسل باشد.");
            if (layout.HeightPx < MinimumHeight || layout.HeightPx > MaximumDimension)
                errors.Add("ارتفاع مرجع باید بین 480 و 16384 پیکسل باشد.");
            if (layout.GridStepX < 1 || layout.GridStepX > 512) errors.Add("گام افقی شبکه باید بین 1 و 512 باشد.");
            if (layout.GridStepY < 1 || layout.GridStepY > 512) errors.Add("گام عمودی شبکه باید بین 1 و 512 باشد.");

            var widgets = layout.Widgets ?? new List<DashboardWidgetPlacement>();
            if (widgets.Count > MaximumWidgets) errors.Add("حداکثر 50 ویجت در هر صفحه مجاز است.");

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var widget in widgets)
            {
                if (widget == null) { errors.Add("ویجت خالی در چیدمان وجود دارد."); continue; }
                if (string.IsNullOrWhiteSpace(widget.Id)) errors.Add("هر ویجت باید شناسه یکتا داشته باشد.");
                else if (!ids.Add(widget.Id)) errors.Add("شناسه ویجت تکراری است: " + widget.Id);
                if (!AllowedTypes.Contains(widget.Type ?? "")) errors.Add("نوع ویجت در رجیستری مجاز نیست: " + (widget.Type ?? "(empty)"));
                else if (widget.Type.StartsWith("ops.", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(layout.PageId, "ops", StringComparison.OrdinalIgnoreCase))
                    errors.Add("ویجت عملیاتی فقط در صفحه ops قابل استفاده است.");
                else if (string.Equals(widget.Type, DashboardWidgetTypes.MarketQuotes, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(layout.PageId, "market", StringComparison.OrdinalIgnoreCase))
                    errors.Add("ویجت بازار فقط در صفحه market قابل استفاده است.");
                else if (string.Equals(widget.Type, DashboardWidgetTypes.RecentWeighTicketsTable, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(layout.PrivacyProfile, "MANAGEMENT", StringComparison.OrdinalIgnoreCase))
                    errors.Add("جدول جزئیات قبض‌ها فقط در پروفایل MANAGEMENT قابل استفاده است.");
                if (!string.IsNullOrWhiteSpace(widget.GroupId) && widget.GroupId.Length > 64)
                    errors.Add("شناسه گروه ویجت بیش از حد مجاز است: " + widget.Id);

                if (widget.Width < MinimumWidgetWidth || widget.Width > MaximumDimension)
                    errors.Add("عرض ویجت باید حداقل 120 و حداکثر 16384 پیکسل باشد: " + widget.Id);
                if (widget.Height < MinimumWidgetHeight || widget.Height > MaximumDimension)
                    errors.Add("ارتفاع ویجت باید حداقل 80 و حداکثر 16384 پیکسل باشد: " + widget.Id);
                if (widget.X < 0 || widget.Y < 0)
                    errors.Add("مختصات ویجت نمی‌تواند منفی باشد: " + widget.Id);
                if (widget.X >= 0 && widget.Y >= 0 && widget.Width > 0 && widget.Height > 0
                    && ((long)widget.X + widget.Width > layout.WidthPx || (long)widget.Y + widget.Height > layout.HeightPx))
                    errors.Add("ویجت از محدوده بوم خارج شده است: " + widget.Id);
            }

            if (layout.PreventOverlap && FindOverlaps(layout).Count > 0)
                errors.Add("چیدمان دارای ویجت‌های هم‌پوشان است؛ هم‌پوشانی را برطرف یا سیاست آن را تغییر دهید.");

            return errors;
        }

        /// <summary>Returns identifier pairs for intersecting widget rectangles.</summary>
        /// <param name="layout">Layout to inspect.</param>
        /// <returns>Pairs of overlapping widget identifiers.</returns>
        public static IList<string> FindOverlaps(DashboardLayoutDocument layout)
        {
            var overlaps = new List<string>();
            if (layout == null || layout.Widgets == null) return overlaps;
            for (int i = 0; i < layout.Widgets.Count; i++)
            {
                var a = layout.Widgets[i];
                if (a == null || a.Width <= 0 || a.Height <= 0) continue;
                for (int j = i + 1; j < layout.Widgets.Count; j++)
                {
                    var b = layout.Widgets[j];
                    if (b == null || b.Width <= 0 || b.Height <= 0) continue;
                    if (Intersects(a, b)) overlaps.Add(a.Id + " / " + b.Id);
                }
            }
            return overlaps;
        }

        /// <summary>Checks whether two widget rectangles intersect with positive area.</summary>
        /// <param name="a">First widget.</param>
        /// <param name="b">Second widget.</param>
        /// <returns>True when the rectangles intersect.</returns>
        public static bool Intersects(DashboardWidgetPlacement a, DashboardWidgetPlacement b)
        {
            if (a == null || b == null) return false;
            return (long)a.X < (long)b.X + b.Width
                && (long)a.X + a.Width > b.X
                && (long)a.Y < (long)b.Y + b.Height
                && (long)a.Y + a.Height > b.Y;
        }

        /// <summary>Rounds a coordinate or dimension to the nearest positive grid step.</summary>
        /// <param name="value">Input value.</param>
        /// <param name="step">Grid step; must be positive.</param>
        /// <returns>Snapped integer value.</returns>
        public static int SnapToGrid(int value, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step));
            return (int)Math.Round(value / (double)step, MidpointRounding.AwayFromZero) * step;
        }

        /// <summary>
        /// Calculates a widget dimension from the total accumulated pointer delta of a resize gesture.
        /// DragDelta events are incremental, so callers must accumulate their deltas before calling this method.
        /// </summary>
        /// <param name="startSize">Dimension before the resize gesture.</param>
        /// <param name="accumulatedPointerDelta">Total pointer movement in viewport coordinates.</param>
        /// <param name="zoom">Canvas zoom factor, for example 0.45 for 45 percent.</param>
        /// <param name="gridStep">Grid step in reference pixels.</param>
        /// <param name="snapEnabled">Whether the resulting dimension snaps to the grid.</param>
        /// <param name="minimum">Minimum allowed dimension.</param>
        /// <param name="maximum">Maximum allowed dimension based on remaining canvas space.</param>
        /// <returns>A rounded, optionally snapped and bounded dimension.</returns>
        public static int CalculateResizedDimension(int startSize, double accumulatedPointerDelta,
            double zoom, int gridStep, bool snapEnabled, int minimum, int maximum)
        {
            if (startSize < 1) throw new ArgumentOutOfRangeException(nameof(startSize));
            if (double.IsNaN(accumulatedPointerDelta) || double.IsInfinity(accumulatedPointerDelta))
                throw new ArgumentOutOfRangeException(nameof(accumulatedPointerDelta));
            if (double.IsNaN(zoom) || double.IsInfinity(zoom) || zoom <= 0)
                throw new ArgumentOutOfRangeException(nameof(zoom));
            if (minimum < 1 || maximum < minimum) throw new ArgumentOutOfRangeException(nameof(maximum));

            double requested = startSize + accumulatedPointerDelta / zoom;
            if (double.IsNaN(requested) || double.IsInfinity(requested)
                || requested > int.MaxValue || requested < int.MinValue)
                throw new ArgumentOutOfRangeException(nameof(accumulatedPointerDelta));

            int result = (int)Math.Round(requested, MidpointRounding.AwayFromZero);
            if (snapEnabled) result = SnapToGrid(result, gridStep);
            return Math.Max(minimum, Math.Min(result, maximum));
        }

        /// <summary>Clamps a coordinate so an item of the supplied size stays inside its extent.</summary>
        /// <param name="value">Requested coordinate.</param>
        /// <param name="extent">Canvas extent.</param>
        /// <param name="size">Item size.</param>
        /// <returns>Clamped coordinate.</returns>
        public static int ClampCoordinate(int value, int extent, int size)
        {
            if (extent < 1 || size < 1 || size > extent) throw new ArgumentOutOfRangeException();
            return Math.Max(0, Math.Min(value, extent - size));
        }
    }
}
