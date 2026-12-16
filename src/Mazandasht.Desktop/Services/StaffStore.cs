using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class StaffRow
    {
        public long Id { get; set; }
        public long Revision { get; set; }
        public string Code { get; set; }
        public string FullName { get; set; }
        public string Unit { get; set; }
        public string Job { get; set; }
        public string DailyRate { get; set; }
        public bool Active { get; set; } = true;
        private StaffRow original;
        internal void MarkClean() { original = (StaffRow)MemberwiseClone(); }
        internal bool Changed => original == null
            ? !string.IsNullOrWhiteSpace(Code + FullName + Unit + Job + DailyRate) || !Active
            : Code != original.Code || FullName != original.FullName || Unit != original.Unit ||
              Job != original.Job || DailyRate != original.DailyRate || Active != original.Active;
    }

    public sealed class StaffSummary
    {
        public string Unit { get; set; }
        public int Count { get; set; }
        public int Active { get; set; }
        public int Missing { get; set; }
        public decimal Total { get; set; }
        public decimal? Average => Active == Missing ? (decimal?)null : Math.Round(Total / (Active - Missing), 0, MidpointRounding.AwayFromZero);
    }

    internal sealed class StaffPage
    {
        public List<StaffRow> Rows = new List<StaffRow>();
        public List<StaffSummary> Groups = new List<StaffSummary>();
        public int Index;
    }

    internal static class StaffStore
    {
        internal const int Size = 200;
        internal static bool Allowed => Session.UserId > 0 && (Session.IsAdministrator || Session.Role == "MANAGER");
        private static void Authorize()
        {
            if (!Allowed) throw new UnauthorizedAccessException("دسترسی به پرونده کارکنان مجاز نیست.");
        }

        private const string Schema = @"
CREATE TABLE IF NOT EXISTS StaffProfiles(
 Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL COLLATE NOCASE UNIQUE CHECK(length(trim(Code))>0),
 FullName TEXT NOT NULL CHECK(length(trim(FullName))>0), Unit TEXT NOT NULL CHECK(length(trim(Unit))>0),
 Job TEXT NOT NULL, DailyRate INTEGER CHECK(DailyRate IS NULL OR (typeof(DailyRate)='integer' AND DailyRate>=0)),
 Active INTEGER NOT NULL CHECK(Active IN (0,1)), Revision INTEGER NOT NULL DEFAULT 1);
CREATE INDEX IF NOT EXISTS StaffUnit ON StaffProfiles(Unit);
INSERT OR IGNORE INTO AppSettings(SettingKey,SettingValue) VALUES('StaffSchema','1');";

        internal static void Initialize()
        {
            Authorize();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(Schema, c, tx)) cmd.ExecuteNonQuery();
                using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey='StaffSchema'", c, tx))
                    if ((string)cmd.ExecuteScalar() != "1") throw new InvalidOperationException("نسخه اطلاعات کارکنان سازگار نیست.");
                tx.Commit();
            }
        }

        private const string Filter = @" FROM StaffProfiles WHERE (@q='' OR instr(lower(Code),lower(@q))>0
 OR instr(FullName,@q)>0 OR instr(Unit,@q)>0 OR instr(Job,@q)>0) AND (@active=0 OR Active=1)";
        internal static StaffPage Read(string search, bool active, int page)
        {
            Authorize();
            var result = new StaffPage();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction(System.Data.IsolationLevel.ReadCommitted))
            using (var cmd = new SQLiteCommand("SELECT Unit,Active,DailyRate" + Filter + " ORDER BY Unit", c, tx))
            {
                cmd.Parameters.AddWithValue("@q", Normalize(search));
                cmd.Parameters.AddWithValue("@active", active ? 1 : 0);
                StaffSummary group = null;
                using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    if (group == null || group.Unit != r.GetString(0))
                    {
                        group = new StaffSummary { Unit = r.GetString(0) };
                        result.Groups.Add(group);
                    }
                    group.Count++;
                    if (r.GetInt64(1) == 0) continue;
                    group.Active++;
                    if (r.IsDBNull(2)) group.Missing++;
                    else group.Total += r.GetInt64(2);
                }
                result.Index = Math.Max(0, Math.Min(page, (result.Groups.Sum(g => g.Count) - 1) / Size));
                cmd.CommandText = "SELECT Id,Revision,Code,FullName,Unit,Job,DailyRate,Active" + Filter + " ORDER BY Id DESC LIMIT @size OFFSET @skip";
                cmd.Parameters.AddWithValue("@size", Size);
                cmd.Parameters.AddWithValue("@skip", result.Index * Size);
                using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var row = new StaffRow { Id = r.GetInt64(0), Revision = r.GetInt64(1), Code = r.GetString(2),
                        FullName = r.GetString(3), Unit = r.GetString(4), Job = r.GetString(5),
                        DailyRate = r.IsDBNull(6) ? "" : r.GetInt64(6).ToString(CultureInfo.InvariantCulture), Active = r.GetInt64(7) == 1 };
                    row.MarkClean();
                    result.Rows.Add(row);
                }
                tx.Commit();
            }
            return result;
        }

        private static string Normalize(string input)
        {
            string s = (input ?? "").Trim().Replace('ي','ی').Replace('ك','ک');
            for (int i = 0; i < 10; i++)
                s = s.Replace((char)('۰'+i),(char)('0'+i)).Replace((char)('٠'+i),(char)('0'+i));
            return s;
        }

        private const string Insert = @"INSERT INTO StaffProfiles(Code,FullName,Unit,Job,DailyRate,Active)
 VALUES(@code,@name,@unit,@job,@rate,@active)";
        private const string Update = @"UPDATE StaffProfiles SET Code=@code,FullName=@name,Unit=@unit,Job=@job,
 DailyRate=@rate,Active=@active,Revision=Revision+1 WHERE Id=@id AND Revision=@rev";
        private const string Audit = @"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
 VALUES(@actor,@action,'StaffProfile',@entity,@time,@detail)";

        internal static void Save(IList<StaffRow> rows)
        {
            Authorize();
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    if (!row.Changed) continue;
                    var label = "ردیف ورود " + (i+1) + " • ";
                    var code = Normalize(row.Code);
                    var name = Normalize(row.FullName);
                    var unit = Normalize(row.Unit);
                    var rate = Normalize(row.DailyRate);
                    long amount = 0;
                    if (code.Length == 0 || name.Length == 0 || unit.Length == 0)
                        throw new ArgumentException(label + "کد، نام و واحد الزامی است.");
                    if (rate.Length > 0 && !long.TryParse(rate, NumberStyles.None, CultureInfo.InvariantCulture, out amount))
                        throw new ArgumentException(label + "نرخ باید ریال صحیح غیرمنفی و بدون جداکننده باشد.");
                    using (var cmd = new SQLiteCommand("SELECT 1 FROM StaffProfiles WHERE Code=@code AND Id<>@id", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@code", code);
                        cmd.Parameters.AddWithValue("@id", row.Id);
                        if (cmd.ExecuteScalar() != null) throw new ArgumentException(label + "کد " + code + " تکراری است.");
                        cmd.CommandText = row.Id == 0 ? Insert : Update;
                        cmd.Parameters.AddWithValue("@rev", row.Revision);
                        cmd.Parameters.AddWithValue("@name", name);
                        cmd.Parameters.AddWithValue("@unit", unit);
                        cmd.Parameters.AddWithValue("@job", Normalize(row.Job));
                        cmd.Parameters.AddWithValue("@rate", rate.Length == 0 ? (object)DBNull.Value : amount);
                        cmd.Parameters.AddWithValue("@active", row.Active ? 1 : 0);
                        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException(label + "اطلاعات تغییر کرده است. دوباره بارگذاری کنید.");
                        long id = row.Id == 0 ? c.LastInsertRowId : row.Id;
                        cmd.Parameters.Clear();
                        cmd.CommandText = Audit;
                        cmd.Parameters.AddWithValue("@actor", Session.UserId);
                        cmd.Parameters.AddWithValue("@action", row.Id == 0 ? "STAFF_CREATE" : "STAFF_UPDATE");
                        cmd.Parameters.AddWithValue("@entity", id.ToString(CultureInfo.InvariantCulture));
                        cmd.Parameters.AddWithValue("@time", DateTime.UtcNow.ToString("o"));
                        cmd.Parameters.AddWithValue("@detail", "rev=" + (row.Revision + 1));
                        cmd.ExecuteNonQuery();
                    }
                }
                tx.Commit();
            }
        }
    }
}
