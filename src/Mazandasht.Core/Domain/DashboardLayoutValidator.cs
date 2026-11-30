using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    public static class DashboardLayoutValidator
    {
        public const int CurrentSchemaVersion = 1;
        public const int MinimumWidth = 640;
        public const int MinimumHeight = 480;
        public const int MaximumDimension = 16384;
        public const int MinimumWidgetWidth = 120;
        public const int MinimumWidgetHeight = 80;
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
            DashboardWidgetTypes.MarketQuotes
        };

        public static DashboardLayoutDocument UpgradeSchema(DashboardLayoutDocument layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (layout.SchemaVersion > CurrentSchemaVersion)
                throw new InvalidOperationException("نسخه چیدمان از نسخه نرم‌افزار جدیدتر است و قابل ویرایش نیست.");
            if (layout.SchemaVersion < 1) layout.SchemaVersion = 1;
            if (layout.Widgets == null) layout.Widgets = new List<DashboardWidgetPlacement>();
            if (layout.GridStepX < 1) layout.GridStepX = 20;
            if (layout.GridStepY < 1) layout.GridStepY = 20;
            return layout;
        }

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

        public static bool Intersects(DashboardWidgetPlacement a, DashboardWidgetPlacement b)
        {
            if (a == null || b == null) return false;
            return (long)a.X < (long)b.X + b.Width
                && (long)a.X + a.Width > b.X
                && (long)a.Y < (long)b.Y + b.Height
                && (long)a.Y + a.Height > b.Y;
        }

        public static int SnapToGrid(int value, int step)
        {
            if (step < 1) throw new ArgumentOutOfRangeException(nameof(step));
            return (int)Math.Round(value / (double)step, MidpointRounding.AwayFromZero) * step;
        }

        public static int ClampCoordinate(int value, int extent, int size)
        {
            if (extent < 1 || size < 1 || size > extent) throw new ArgumentOutOfRangeException();
            return Math.Max(0, Math.Min(value, extent - size));
        }
    }
}
