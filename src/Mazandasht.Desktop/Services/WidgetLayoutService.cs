using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class DashboardLayoutVersionInfo
    {
        public int VersionNo { get; set; }
        public string CreatedAt { get; set; }
        public string CreatedBy { get; set; }
    }

    /// <summary>
    /// Stores dashboard drafts and immutable published snapshots in the local database.
    /// This service is the authorization boundary for all layout mutations.
    /// </summary>
    public static class WidgetLayoutService
    {
        private const int MaximumJsonLength = 1024 * 1024;

        public static DashboardLayoutDocument LoadDraft(string displayKey, string pageId,
            string privacyProfile, int widthPx, int heightPx)
        {
            EnsureProfileReadAllowed(privacyProfile);
            string key = BuildKey(displayKey, pageId, privacyProfile);
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT DraftJson FROM DashboardLayouts WHERE LayoutKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                var value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value)
                    return DashboardLayoutFactory.CreateDefault(displayKey, pageId, privacyProfile, widthPx, heightPx);

                var layout = Deserialize(Convert.ToString(value, CultureInfo.InvariantCulture));
                ValidateLoaded(layout, displayKey, pageId, privacyProfile);
                return layout;
            }
        }

        public static DashboardLayoutDocument LoadPublished(string displayKey, string pageId, string privacyProfile)
        {
            EnsureProfileReadAllowed(privacyProfile);
            string key = BuildKey(displayKey, pageId, privacyProfile);
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT PublishedJson FROM DashboardLayouts WHERE LayoutKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                var value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value || string.IsNullOrWhiteSpace(Convert.ToString(value, CultureInfo.InvariantCulture)))
                    return null;
                var layout = Deserialize(Convert.ToString(value, CultureInfo.InvariantCulture));
                ValidateLoaded(layout, displayKey, pageId, privacyProfile);
                return layout;
            }
        }

        public static int GetPublishedVersion(string displayKey, string pageId, string privacyProfile)
        {
            string key = BuildKey(displayKey, pageId, privacyProfile);
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT PublishedVersion FROM DashboardLayouts WHERE LayoutKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                var value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
        }

        public static IList<DashboardLayoutVersionInfo> GetHistory(string displayKey, string pageId, string privacyProfile)
        {
            EnsureProfileReadAllowed(privacyProfile);
            string key = BuildKey(displayKey, pageId, privacyProfile);
            var result = new List<DashboardLayoutVersionInfo>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT v.VersionNo,v.CreatedAt,u.DisplayName
FROM DashboardLayoutVersions v LEFT JOIN AppUsers u ON u.Id=v.CreatedBy
WHERE v.LayoutKey=@k ORDER BY v.VersionNo DESC LIMIT 20", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) result.Add(new DashboardLayoutVersionInfo
                    {
                        VersionNo = r.GetInt32(0),
                        CreatedAt = r.IsDBNull(1) ? "" : r.GetString(1),
                        CreatedBy = r.IsDBNull(2) ? "کاربر نامشخص" : r.GetString(2)
                    });
            }
            return result;
        }

        public static DashboardLayoutDocument LoadPreviousVersion(string displayKey, string pageId, string privacyProfile)
        {
            EnsureProfileReadAllowed(privacyProfile);
            string key = BuildKey(displayKey, pageId, privacyProfile);
            int current = GetPublishedVersion(displayKey, pageId, privacyProfile);
            if (current < 2) return null;
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT LayoutJson FROM DashboardLayoutVersions
WHERE LayoutKey=@k AND VersionNo<@v ORDER BY VersionNo DESC LIMIT 1", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@v", current);
                var value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value) return null;
                var previous = Deserialize(Convert.ToString(value, CultureInfo.InvariantCulture));
                ValidateLoaded(previous, displayKey, pageId, privacyProfile);
                return previous;
            }
        }

        public static void SaveDraft(DashboardLayoutDocument layout)
        {
            EnsureManager();
            ValidateLayout(layout);
            string key = BuildKey(layout.DisplayKey, layout.PageId, layout.PrivacyProfile);
            string json = Serialize(layout);
            string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                UpsertDraft(c, tx, key, layout, json, now);
                WriteAudit(c, tx, "SAVE_DASHBOARD_LAYOUT_DRAFT", key, now,
                    "Schema=" + layout.SchemaVersion.ToString(CultureInfo.InvariantCulture)
                    + "; Widgets=" + layout.Widgets.Count.ToString(CultureInfo.InvariantCulture));
                tx.Commit();
            }
        }

        public static int Publish(DashboardLayoutDocument layout)
        {
            EnsureManager();
            ValidateLayout(layout);
            string key = BuildKey(layout.DisplayKey, layout.PageId, layout.PrivacyProfile);
            string json = Serialize(layout);
            string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                UpsertDraft(c, tx, key, layout, json, now);
                int currentVersion;
                using (var read = new SQLiteCommand("SELECT PublishedVersion FROM DashboardLayouts WHERE LayoutKey=@k", c, tx))
                {
                    read.Parameters.AddWithValue("@k", key);
                    currentVersion = Convert.ToInt32(read.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                int nextVersion = checked(currentVersion + 1);
                using (var history = new SQLiteCommand(@"INSERT INTO DashboardLayoutVersions(LayoutKey,VersionNo,LayoutJson,CreatedAt,CreatedBy)
VALUES(@k,@v,@j,@t,@u)", c, tx))
                {
                    history.Parameters.AddWithValue("@k", key);
                    history.Parameters.AddWithValue("@v", nextVersion);
                    history.Parameters.AddWithValue("@j", json);
                    history.Parameters.AddWithValue("@t", now);
                    history.Parameters.AddWithValue("@u", Session.UserId);
                    history.ExecuteNonQuery();
                }
                using (var publish = new SQLiteCommand(@"UPDATE DashboardLayouts
SET PublishedJson=@j,PublishedVersion=@v,UpdatedAt=@t,UpdatedBy=@u
WHERE LayoutKey=@k", c, tx))
                {
                    publish.Parameters.AddWithValue("@j", json);
                    publish.Parameters.AddWithValue("@v", nextVersion);
                    publish.Parameters.AddWithValue("@t", now);
                    publish.Parameters.AddWithValue("@u", Session.UserId);
                    publish.Parameters.AddWithValue("@k", key);
                    publish.ExecuteNonQuery();
                }
                WriteAudit(c, tx, "PUBLISH_DASHBOARD_LAYOUT", key, now, "PublishedVersion=" + nextVersion.ToString(CultureInfo.InvariantCulture));
                tx.Commit();
                return nextVersion;
            }
        }

        private static void UpsertDraft(SQLiteConnection c, SQLiteTransaction tx, string key,
            DashboardLayoutDocument layout, string json, string now)
        {
            using (var update = new SQLiteCommand(@"UPDATE DashboardLayouts SET
DisplayKey=@d,PageId=@p,PrivacyProfile=@r,SchemaVersion=@s,WidthPx=@w,HeightPx=@h,
GridStepX=@gx,GridStepY=@gy,SnapEnabled=@snap,PreventOverlap=@overlap,DraftJson=@j,
UpdatedAt=@t,UpdatedBy=@u WHERE LayoutKey=@k", c, tx))
            {
                BindLayout(update, key, layout, json, now);
                if (update.ExecuteNonQuery() > 0) return;
            }

            using (var insert = new SQLiteCommand(@"INSERT INTO DashboardLayouts
(LayoutKey,DisplayKey,PageId,PrivacyProfile,SchemaVersion,WidthPx,HeightPx,GridStepX,GridStepY,
SnapEnabled,PreventOverlap,DraftJson,PublishedJson,PublishedVersion,UpdatedAt,UpdatedBy)
VALUES(@k,@d,@p,@r,@s,@w,@h,@gx,@gy,@snap,@overlap,@j,NULL,0,@t,@u)", c, tx))
            {
                BindLayout(insert, key, layout, json, now);
                insert.ExecuteNonQuery();
            }
        }

        private static void BindLayout(SQLiteCommand command, string key, DashboardLayoutDocument layout, string json, string now)
        {
            command.Parameters.AddWithValue("@k", key);
            command.Parameters.AddWithValue("@d", layout.DisplayKey);
            command.Parameters.AddWithValue("@p", layout.PageId);
            command.Parameters.AddWithValue("@r", layout.PrivacyProfile);
            command.Parameters.AddWithValue("@s", layout.SchemaVersion);
            command.Parameters.AddWithValue("@w", layout.WidthPx);
            command.Parameters.AddWithValue("@h", layout.HeightPx);
            command.Parameters.AddWithValue("@gx", layout.GridStepX);
            command.Parameters.AddWithValue("@gy", layout.GridStepY);
            command.Parameters.AddWithValue("@snap", layout.SnapEnabled ? 1 : 0);
            command.Parameters.AddWithValue("@overlap", layout.PreventOverlap ? 1 : 0);
            command.Parameters.AddWithValue("@j", json);
            command.Parameters.AddWithValue("@t", now);
            command.Parameters.AddWithValue("@u", Session.UserId);
        }

        private static void WriteAudit(SQLiteConnection c, SQLiteTransaction tx, string action,
            string key, string now, string details)
        {
            using (var audit = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,'DashboardLayout',@k,@t,@d)", c, tx))
            {
                audit.Parameters.AddWithValue("@u", Session.UserId);
                audit.Parameters.AddWithValue("@a", action);
                audit.Parameters.AddWithValue("@k", key);
                audit.Parameters.AddWithValue("@t", now);
                audit.Parameters.AddWithValue("@d", details);
                audit.ExecuteNonQuery();
            }
        }

        private static void ValidateLoaded(DashboardLayoutDocument layout, string displayKey, string pageId, string privacyProfile)
        {
            if (!string.Equals(layout.DisplayKey, displayKey, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(layout.PageId, pageId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(layout.PrivacyProfile, privacyProfile, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("کلیدهای نمایشگر، صفحه یا حریم خصوصی با رکورد ذخیره‌شده مطابقت ندارند.");
            var errors = DashboardLayoutValidator.Validate(layout);
            if (errors.Count > 0) throw new InvalidDataException("چیدمان ذخیره‌شده نامعتبر است: " + string.Join("؛ ", errors));
        }

        private static void ValidateLayout(DashboardLayoutDocument layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            DashboardLayoutValidator.UpgradeSchema(layout);
            var errors = DashboardLayoutValidator.Validate(layout);
            if (errors.Count > 0) throw new ArgumentException(string.Join(Environment.NewLine, errors));
            if (Session.UserId <= 0) throw new UnauthorizedAccessException("نشست کاربری معتبر نیست.");
        }

        private static void EnsureManager()
        {
            if (!DashboardLayoutValidator.CanManageLayouts(Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("فقط توسعه‌دهنده یا مدیر مجاز به ویرایش و انتشار چیدمان است.");
        }

        private static void EnsureProfileReadAllowed(string privacyProfile)
        {
            if (!DashboardLayoutValidator.CanAccessPrivacyProfile(privacyProfile, Session.Role, Session.IsAdministrator))
                throw new UnauthorizedAccessException("دسترسی به Layout محرمانه مدیریتی برای این نقش مجاز نیست.");
        }

        private static string BuildKey(string displayKey, string pageId, string privacyProfile)
        {
            if (string.IsNullOrWhiteSpace(displayKey) || string.IsNullOrWhiteSpace(pageId) || string.IsNullOrWhiteSpace(privacyProfile))
                throw new ArgumentException("شناسه نمایشگر، صفحه و پروفایل الزامی است.");
            return displayKey.Trim().ToUpperInvariant() + "|" + pageId.Trim().ToLowerInvariant() + "|" + privacyProfile.Trim().ToUpperInvariant();
        }

        private static string Serialize(DashboardLayoutDocument layout)
        {
            return new JavaScriptSerializer { MaxJsonLength = MaximumJsonLength }.Serialize(layout);
        }

        private static DashboardLayoutDocument Deserialize(string json)
        {
            var layout = new JavaScriptSerializer { MaxJsonLength = MaximumJsonLength }
                .Deserialize<DashboardLayoutDocument>(json);
            return DashboardLayoutValidator.UpgradeSchema(layout);
        }
    }
}
