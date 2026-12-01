using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class DashboardProfileSettings
    {
        public int RotationSeconds { get; set; }
        public bool AutoRotate { get; set; }
        public string DefaultDateRangePreset { get; set; }
        public string PeriodStartDateIso { get; set; }
        public List<string> EnabledPages { get; set; }
        public bool EnableNerkhAra { get; set; }
        public bool EnableFrankfurter { get; set; }
        public bool EnableTabloo { get; set; }
        public bool EnableCustom { get; set; }
        public string CustomEndpoint { get; set; }
        public string CustomSymbol { get; set; }
        public string CustomName { get; set; }
        public string CustomUnit { get; set; }
        public string CustomPricePath { get; set; }
        public string CustomTimestampPath { get; set; }

        public static DashboardProfileSettings Defaults()
        {
            return new DashboardProfileSettings
            {
                RotationSeconds = 10,
                AutoRotate = true,
                DefaultDateRangePreset = DashboardDateRangeResolver.Last7Days,
                PeriodStartDateIso = "",
                EnabledPages = new List<string> { "ops", "sorting", "partner", "finance", "inventory", "cheques", "workforce", "rice", "market" },
                EnableNerkhAra = true,
                EnableFrankfurter = true,
                EnableTabloo = true,
                EnableCustom = false,
                CustomEndpoint = "",
                CustomSymbol = "CUSTOM",
                CustomName = "منبع اختصاصی",
                CustomUnit = "",
                CustomPricePath = "price",
                CustomTimestampPath = "updated_at"
            };
        }
    }

    /// <summary>Persists user-approved TV Wall configuration in the local SQLite settings store.</summary>
    public static class DashboardProfileService
    {
        private const string SettingKey = "EXECUTIVE_DASHBOARD_V1";
        private static readonly string[] AllowedPages =
        {
            "ops", "sorting", "partner", "finance", "inventory", "cheques", "workforce", "rice", "market"
        };

        public static DashboardProfileSettings Load()
        {
            string json = null;
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", SettingKey);
                var value = cmd.ExecuteScalar();
                if (value != null && value != DBNull.Value) json = Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            if (string.IsNullOrWhiteSpace(json)) return DashboardProfileSettings.Defaults();
            try
            {
                var settings = new JavaScriptSerializer().Deserialize<DashboardProfileSettings>(json);
                return Normalize(settings);
            }
            catch
            {
                return DashboardProfileSettings.Defaults();
            }
        }

        public static void Save(DashboardProfileSettings settings)
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("فقط توسعه‌دهنده یا مدیر مجاز به تغییر چیدمان TV Wall است.");

            settings = Normalize(settings);
            Validate(settings);
            var json = new JavaScriptSerializer().Serialize(settings);

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT OR REPLACE INTO AppSettings(SettingKey,SettingValue)
VALUES(@k,@v)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@k", SettingKey);
                    cmd.Parameters.AddWithValue("@v", json);
                    cmd.ExecuteNonQuery();
                }
                using (var audit = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,'UPDATE_TVWALL_PROFILE','DashboardProfile','EXECUTIVE',@t,@d)", c, tx))
                {
                    audit.Parameters.AddWithValue("@u", Session.UserId);
                    audit.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    audit.Parameters.AddWithValue("@d", "RotationSeconds=" + settings.RotationSeconds.ToString(CultureInfo.InvariantCulture)
                        + "; Pages=" + string.Join(",", settings.EnabledPages));
                    audit.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private static DashboardProfileSettings Normalize(DashboardProfileSettings settings)
        {
            if (settings == null) return DashboardProfileSettings.Defaults();
            var defaults = DashboardProfileSettings.Defaults();
            if (settings.EnabledPages == null) settings.EnabledPages = defaults.EnabledPages;
            settings.EnabledPages = settings.EnabledPages
                .Where(p => AllowedPages.Contains(p, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (settings.RotationSeconds < 5 || settings.RotationSeconds > 600) settings.RotationSeconds = defaults.RotationSeconds;
            settings.DefaultDateRangePreset = DashboardDateRangeResolver.NormalizePreset(settings.DefaultDateRangePreset);
            if (settings.PeriodStartDateIso == null) settings.PeriodStartDateIso = "";
            DateTime configuredPeriodStart;
            if (!string.IsNullOrWhiteSpace(settings.PeriodStartDateIso)
                && !DateTime.TryParseExact(settings.PeriodStartDateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out configuredPeriodStart))
                settings.PeriodStartDateIso = "";
            if (settings.DefaultDateRangePreset == DashboardDateRangeResolver.PeriodToDate
                && string.IsNullOrWhiteSpace(settings.PeriodStartDateIso))
                settings.DefaultDateRangePreset = DashboardDateRangeResolver.Last7Days;
            if (settings.CustomEndpoint == null) settings.CustomEndpoint = "";
            if (settings.CustomSymbol == null) settings.CustomSymbol = defaults.CustomSymbol;
            if (settings.CustomName == null) settings.CustomName = defaults.CustomName;
            if (settings.CustomUnit == null) settings.CustomUnit = "";
            if (settings.CustomPricePath == null) settings.CustomPricePath = defaults.CustomPricePath;
            if (settings.CustomTimestampPath == null) settings.CustomTimestampPath = defaults.CustomTimestampPath;
            return settings;
        }

        private static void Validate(DashboardProfileSettings settings)
        {
            if (settings.EnabledPages.Count == 0) throw new ArgumentException("حداقل یک صفحه باید برای TV Wall انتخاب شود.");
            if (!string.IsNullOrWhiteSpace(settings.PeriodStartDateIso))
            {
                DateTime periodStart;
                if (!DateTime.TryParseExact(settings.PeriodStartDateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out periodStart))
                    throw new ArgumentException("تاریخ ابتدای دوره باید به‌صورت تاریخ معتبر ذخیره شود.");
            }
            if (settings.DefaultDateRangePreset == DashboardDateRangeResolver.PeriodToDate
                && string.IsNullOrWhiteSpace(settings.PeriodStartDateIso))
                throw new ArgumentException("برای انتخاب پیش‌فرض «ابتدای دوره تا امروز»، ابتدا تاریخ ابتدای دوره را تعیین کنید.");
            if (settings.EnableCustom)
            {
                if (string.IsNullOrWhiteSpace(settings.CustomEndpoint)) throw new ArgumentException("برای فعال‌کردن منبع اختصاصی، آدرس HTTPS الزامی است.");
                Uri uri;
                if (!Uri.TryCreate(settings.CustomEndpoint.Trim(), UriKind.Absolute, out uri)
                    || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(uri.Host)
                    || !string.IsNullOrEmpty(uri.UserInfo))
                    throw new ArgumentException("آدرس منبع اختصاصی باید HTTPS معتبر و بدون اطلاعات ورود داخل URL باشد.");
            }
        }
    }
}
