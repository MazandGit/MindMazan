using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Mazandasht.Desktop.Services
{
    public sealed class WorkGroupRow
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Title { get; set; }
        public string Type { get; set; }
        public string CostCenterCode { get; set; }
    }

    public sealed class WeighbridgeSourceOption
    {
        public long Id { get; set; }
        public string DocumentNo { get; set; }
        public string PartyName { get; set; }
        public string Direction { get; set; }
        public decimal NetKg { get; set; }
        public override string ToString() { return DocumentNo + " | " + PartyName + " | " + Direction + " | " + NetKg.ToString(CultureInfo.InvariantCulture) + " kg"; }
    }

    public sealed class WorkforceOverheadRow
    {
        public int Id { get; set; }
        public string ExpenseCode { get; set; }
        public long AmountRial { get; set; }
        public string Driver { get; set; }
        public long DistributedRial { get; set; }
        public string DocumentNo { get; set; }
        public string DocumentStatus { get; set; }
    }

    public sealed class WorkforceDailySummary
    {
        public int SheetId { get; set; }
        public string Status { get; set; }
        public int IndividualCount { get; set; }
        public int AggregateCount { get; set; }
        public int MaleCount { get; set; }
        public int FemaleCount { get; set; }
        public int DurationMinutes { get; set; }
        public int OvertimeMinutes { get; set; }
        public decimal AllocatedKg { get; set; }
        public long OverheadRial { get; set; }
    }

    public sealed class WorkforceAttendanceRow
    {
        public int Id { get; set; }
        public string GroupCode { get; set; }
        public string Gender { get; set; }
        public int Headcount { get; set; }
        public int DurationMinutes { get; set; }
        public int OvertimeMinutes { get; set; }
        public string Notes { get; set; }
    }

    public sealed class WorkforceAllocationRow
    {
        public int Id { get; set; }
        public string GroupTitle { get; set; }
        public string Stage { get; set; }
        public string SourceDocumentNo { get; set; }
        public decimal AllocatedKg { get; set; }
        public int DurationMinutes { get; set; }
        public int OvertimeMinutes { get; set; }
    }

    /// <summary>Daily attendance and work allocation are deliberately separate ledgers.</summary>
    public static class WorkforceService
    {
        public static IList<WeighbridgeSourceOption> GetApprovedSources()
        {
            var rows = new List<WeighbridgeSourceOption>();
            using (var c=Database.Open())
            using (var cmd=new SQLiteCommand(@"SELECT w.Id,d.DocumentNo,p.Name,w.Direction,CAST(w.NetWeightKg AS TEXT)
FROM WeighbridgeOperations w JOIN Documents d ON d.Id=w.SourceDocumentId JOIN Parties p ON p.Id=w.PartyId
WHERE w.Status='APPROVED' ORDER BY d.DocumentDate DESC LIMIT 300",c))
            using (var r=cmd.ExecuteReader()) while(r.Read()) rows.Add(new WeighbridgeSourceOption { Id=r.GetInt64(0),DocumentNo=r.GetString(1),PartyName=r.GetString(2),Direction=r.GetString(3),NetKg=decimal.Parse(r.GetString(4),CultureInfo.InvariantCulture) });
            return rows;
        }

        public static IList<WorkGroupRow> GetWorkGroups()
        {
            EnsureDefaultGroups();
            var rows = new List<WorkGroupRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand("SELECT Id,Code,Title,WorkGroupType,COALESCE(CostCenterCode,'') FROM WorkGroups WHERE IsActive=1 ORDER BY Code", c))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new WorkGroupRow { Id=r.GetInt32(0), Code=r.GetString(1), Title=r.GetString(2), Type=r.GetString(3), CostCenterCode=r.GetString(4) });
            return rows;
        }

        public static int GetOrCreateDailySheet(DateTime workDate)
        {
            if (workDate == DateTime.MinValue) throw new ArgumentException("تاریخ کارکرد معتبر نیست.");
            string date = workDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand(@"INSERT OR IGNORE INTO WorkforceDailySheets(WorkDate,Status,Version,UpdatedAt,UpdatedBy)
VALUES(@d,'OPEN',1,@t,@u)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d", date);
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@u", Session.UserId);
                    cmd.ExecuteNonQuery();
                }
                int id;
                using (var cmd = new SQLiteCommand("SELECT Id FROM WorkforceDailySheets WHERE WorkDate=@d", c, tx))
                {
                    cmd.Parameters.AddWithValue("@d", date);
                    id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                tx.Commit();
                return id;
            }
        }

        public static void AddAggregateAttendance(int sheetId, string groupCode, string gender, int headcount,
            int durationMinutes, int overtimeMinutes, string notes)
        {
            if (sheetId <= 0) throw new ArgumentOutOfRangeException(nameof(sheetId));
            if (string.IsNullOrWhiteSpace(groupCode)) throw new ArgumentException("کد گروه کاری الزامی است.");
            if (gender != "MALE" && gender != "FEMALE" && gender != "UNSPECIFIED") throw new ArgumentException("جنسیت نامعتبر است.");
            if (headcount <= 0 || durationMinutes < 0 || overtimeMinutes < 0 || overtimeMinutes > durationMinutes)
                throw new ArgumentException("تعداد نفرات یا مدت کارکرد نامعتبر است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureSheetEditable(c, tx, sheetId);
                using (var cmd = new SQLiteCommand(@"INSERT INTO DailyAttendance
(DailySheetId,EmployeeProfileId,AggregateGroupCode,Gender,Headcount,DurationMinutes,OvertimeMinutes,AttendanceType,Notes,CreatedAt,CreatedBy)
VALUES(@s,NULL,@g,@sex,@n,@duration,@ot,'AGGREGATE',@notes,@at,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", sheetId); cmd.Parameters.AddWithValue("@g", groupCode);
                    cmd.Parameters.AddWithValue("@sex", gender); cmd.Parameters.AddWithValue("@n", headcount);
                    cmd.Parameters.AddWithValue("@duration", durationMinutes); cmd.Parameters.AddWithValue("@ot", overtimeMinutes);
                    cmd.Parameters.AddWithValue("@notes", notes ?? ""); cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId); cmd.ExecuteNonQuery();
                }
                Audit(c, tx, "WORKFORCE_ATTENDANCE_ADD", "WorkforceDailySheets", sheetId, "Aggregate attendance: " + groupCode + ", " + headcount);
                tx.Commit();
            }
        }

        public static void AddAllocation(int sheetId, int workGroupId, long? sourceOperationId, string stage,
            decimal allocatedKg, int durationMinutes, int overtimeMinutes, int maleCount, int femaleCount, string notes)
        {
            if (sheetId <= 0 || workGroupId <= 0) throw new ArgumentOutOfRangeException();
            if (string.IsNullOrWhiteSpace(stage)) throw new ArgumentException("مرحله کاری الزامی است.");
            if (allocatedKg < 0m || durationMinutes < 0 || overtimeMinutes < 0 || overtimeMinutes > durationMinutes ||
                maleCount < 0 || femaleCount < 0) throw new ArgumentException("مقادیر تخصیص نامعتبر است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureSheetEditable(c, tx, sheetId);
                if (sourceOperationId.HasValue)
                {
                    decimal sourceKg;
                    using (var cmd = new SQLiteCommand(@"SELECT CAST(NetWeightKg AS TEXT) FROM WeighbridgeOperations
WHERE Id=@id AND Status='APPROVED'", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", sourceOperationId.Value);
                        object value = cmd.ExecuteScalar();
                        if (value == null || value == DBNull.Value) throw new InvalidOperationException("قبض باسکول تأییدشده پیدا نشد.");
                        sourceKg = decimal.Parse(Convert.ToString(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                    }
                    decimal already;
                    using (var cmd = new SQLiteCommand(@"SELECT COALESCE(SUM(CAST(AllocatedKg AS NUMERIC)),0)
FROM DailyWorkAllocations WHERE WeighbridgeOperationId=@id AND WorkStageCode=@stage", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", sourceOperationId.Value); cmd.Parameters.AddWithValue("@stage", stage.Trim());
                        already = Convert.ToDecimal(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                    }
                    if (already + allocatedKg > sourceKg)
                        throw new InvalidOperationException("مجموع تخصیص این قبض در این مرحله از وزن خالص باسکول بیشتر می‌شود.");
                }
                using (var cmd = new SQLiteCommand(@"INSERT INTO DailyWorkAllocations
(DailySheetId,WeighbridgeOperationId,WorkGroupId,WorkStageCode,AllocatedKg,DurationMinutes,OvertimeMinutes,MaleCount,FemaleCount,Notes,CreatedAt,CreatedBy)
VALUES(@s,@source,@group,@stage,@kg,@duration,@ot,@male,@female,@notes,@at,@user)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", sheetId); cmd.Parameters.AddWithValue("@source", sourceOperationId.HasValue ? (object)sourceOperationId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@group", workGroupId); cmd.Parameters.AddWithValue("@stage", stage.Trim());
                    cmd.Parameters.AddWithValue("@kg", allocatedKg.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@duration", durationMinutes); cmd.Parameters.AddWithValue("@ot", overtimeMinutes);
                    cmd.Parameters.AddWithValue("@male", maleCount); cmd.Parameters.AddWithValue("@female", femaleCount);
                    cmd.Parameters.AddWithValue("@notes", notes ?? ""); cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@user", Session.UserId); cmd.ExecuteNonQuery();
                }
                Audit(c, tx, "WORKFORCE_ALLOCATION_ADD", "WorkforceDailySheets", sheetId, stage.Trim());
                tx.Commit();
            }
        }

        internal static void ValidateOverheadDriver(string driver)
        {
            if (driver == "DIRECT_COST")
                throw new NotSupportedException("تسهیم بر اساس هزینه مستقیم تا زمان ثبت مبنای هزینه مستقیم برای هر گروه غیرفعال است.");
            string[] supported = { "TONNAGE", "WORK_HOURS", "PERSON_HOURS", "EQUAL_SHARE" };
            if (!supported.Contains(driver))
                throw new ArgumentException("مبنای تسهیم سربار نامعتبر است.");
        }

        public static void AddOverheadPool(int sheetId, string expenseCode, long amountRial, string driver)
        {
            ValidateOverheadDriver(driver);
            if (sheetId <= 0 || string.IsNullOrWhiteSpace(expenseCode) || amountRial <= 0)
                throw new ArgumentException("اطلاعات سربار نامعتبر است.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureSheetEditable(c, tx, sheetId);
                using (var cmd = new SQLiteCommand(@"INSERT INTO DailyOverheadPools(DailySheetId,ExpenseCode,AmountRial,AllocationDriver,Notes)
VALUES(@s,@code,@amount,@driver,'')", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", sheetId); cmd.Parameters.AddWithValue("@code", expenseCode.Trim());
                    cmd.Parameters.AddWithValue("@amount", amountRial); cmd.Parameters.AddWithValue("@driver", driver); cmd.ExecuteNonQuery();
                }
                int poolId = Convert.ToInt32(new SQLiteCommand("SELECT last_insert_rowid()", c, tx).ExecuteScalar(), CultureInfo.InvariantCulture);
                DistributePool(c, tx, poolId, sheetId, amountRial, driver);
                WorkforceOverheadAccountingService.CreateExpenseDocumentForPool(c, tx, poolId, sheetId, expenseCode, amountRial);
                Audit(c, tx, "WORKFORCE_OVERHEAD_ADD", "DailyOverheadPools", poolId, driver);
                tx.Commit();
            }
        }

        private static void DistributePool(SQLiteConnection c, SQLiteTransaction tx, int poolId, int sheetId, long amount, string driver)
        {
            var groups = new List<Tuple<int, decimal>>();
            string sql;
            switch (driver)
            {
                case "TONNAGE":
                    sql = "SELECT WorkGroupId,AllocatedKg FROM DailyWorkAllocations WHERE DailySheetId=@s";
                    break;
                case "WORK_HOURS":
                    sql = "SELECT WorkGroupId,SUM(DurationMinutes) FROM DailyWorkAllocations WHERE DailySheetId=@s GROUP BY WorkGroupId";
                    break;
                case "PERSON_HOURS":
                    sql = "SELECT WorkGroupId,SUM((MaleCount+FemaleCount)*DurationMinutes) FROM DailyWorkAllocations WHERE DailySheetId=@s GROUP BY WorkGroupId";
                    break;
                case "DIRECT_COST":
                    sql = "SELECT WorkGroupId,1 FROM DailyWorkAllocations WHERE DailySheetId=@s GROUP BY WorkGroupId";
                    break;
                case "EQUAL_SHARE":
                    sql = @"SELECT DISTINCT g.Id,1
FROM WorkGroups g
WHERE g.IsActive=1 AND (
    EXISTS(SELECT 1 FROM DailyWorkAllocations a WHERE a.DailySheetId=@s AND a.WorkGroupId=g.Id)
    OR EXISTS(SELECT 1 FROM DailyAttendance da WHERE da.DailySheetId=@s AND da.AggregateGroupCode=g.Code)
)";
                    break;
                default:
                    throw new NotSupportedException("مبنای تسهیم سربار پیاده‌سازی نشده است.");
            }
            using (var cmd = new SQLiteCommand(sql, c, tx))
            {
                cmd.Parameters.AddWithValue("@s", sheetId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        int groupId=r.GetInt32(0);
                        decimal value=driver=="TONNAGE"
                            ? decimal.Parse(Convert.ToString(r.GetValue(1),CultureInfo.InvariantCulture),CultureInfo.InvariantCulture)
                            : Convert.ToDecimal(r.GetValue(1),CultureInfo.InvariantCulture);
                        var existing=groups.FirstOrDefault(x=>x.Item1==groupId);
                        if(existing==null) groups.Add(Tuple.Create(groupId,value));
                        else { int index=groups.IndexOf(existing); groups[index]=Tuple.Create(groupId,existing.Item2+value); }
                    }
            }
            if (groups.Count == 0)
            {
                if (amount != 0) throw new InvalidOperationException("برای روش انتخاب‌شده مبنای تخصیص وجود ندارد.");
                return;
            }
            decimal total = groups.Sum(x => x.Item2);
            if (total <= 0m) throw new InvalidOperationException("مبنای تخصیص سربار صفر است.");
            var shares = groups.Select(x => new {
                Id=x.Item1, Exact=amount * x.Item2 / total
            }).Select(x => new {
                x.Id, Floor=(long)Math.Floor(x.Exact), Fraction=x.Exact-Math.Floor(x.Exact)
            }).ToList();
            long remainder = amount - shares.Sum(x => x.Floor);
            var bonus = new HashSet<int>(shares.OrderByDescending(x => x.Fraction).ThenBy(x => x.Id).Take((int)remainder).Select(x => x.Id));
            foreach (var s in shares)
            {
                string costCenterCode;
                using (var group = new SQLiteCommand("SELECT COALESCE(CostCenterCode,'') FROM WorkGroups WHERE Id=@id AND IsActive=1", c, tx))
                {
                    group.Parameters.AddWithValue("@id", s.Id);
                    costCenterCode = Convert.ToString(group.ExecuteScalar(), CultureInfo.InvariantCulture);
                }
                if (string.IsNullOrWhiteSpace(costCenterCode))
                    throw new InvalidOperationException("برای گروه کاری " + s.Id + " مرکز هزینه فعال تعیین نشده است؛ تسهیم سربار متوقف شد.");
                CostCenterService.EnsureActiveCostCenter(c, tx, costCenterCode);
                using (var cmd = new SQLiteCommand(@"INSERT INTO DailyOverheadDistributions(OverheadPoolId,WorkGroupId,DriverValue,AmountRial,CostCenterCode)
VALUES(@p,@g,@d,@a,@cost)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@p", poolId); cmd.Parameters.AddWithValue("@g", s.Id);
                    cmd.Parameters.AddWithValue("@d", groups.First(x => x.Item1 == s.Id).Item2.ToString(CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@a", s.Floor + (bonus.Contains(s.Id) ? 1L : 0L));
                    cmd.Parameters.AddWithValue("@cost", costCenterCode);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static IList<WorkforceAttendanceRow> GetAttendance(int sheetId)
        {
            var rows = new List<WorkforceAttendanceRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT Id,COALESCE(AggregateGroupCode,''),COALESCE(Gender,'UNSPECIFIED'),Headcount,DurationMinutes,OvertimeMinutes,COALESCE(Notes,'')
FROM DailyAttendance WHERE DailySheetId=@s ORDER BY Id", c))
            {
                cmd.Parameters.AddWithValue("@s", sheetId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new WorkforceAttendanceRow { Id=r.GetInt32(0), GroupCode=r.GetString(1), Gender=r.GetString(2),
                        Headcount=r.GetInt32(3), DurationMinutes=r.GetInt32(4), OvertimeMinutes=r.GetInt32(5), Notes=r.GetString(6) });
            }
            return rows;
        }

        public static IList<WorkforceAllocationRow> GetAllocations(int sheetId)
        {
            var rows = new List<WorkforceAllocationRow>();
            using (var c = Database.Open())
            using (var cmd = new SQLiteCommand(@"SELECT a.Id,g.Title,a.WorkStageCode,COALESCE(d.DocumentNo,''),CAST(a.AllocatedKg AS TEXT),a.DurationMinutes,a.OvertimeMinutes
FROM DailyWorkAllocations a JOIN WorkGroups g ON g.Id=a.WorkGroupId
LEFT JOIN WeighbridgeOperations w ON w.Id=a.WeighbridgeOperationId
LEFT JOIN Documents d ON d.Id=w.SourceDocumentId
WHERE a.DailySheetId=@s ORDER BY a.Id", c))
            {
                cmd.Parameters.AddWithValue("@s", sheetId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new WorkforceAllocationRow { Id=r.GetInt32(0), GroupTitle=r.GetString(1), Stage=r.GetString(2),
                        SourceDocumentNo=r.GetString(3), AllocatedKg=decimal.Parse(r.GetString(4), CultureInfo.InvariantCulture),
                        DurationMinutes=r.GetInt32(5), OvertimeMinutes=r.GetInt32(6) });
            }
            return rows;
        }

        public static IList<WorkforceOverheadRow> GetOverheads(int sheetId)
        {
            var rows=new List<WorkforceOverheadRow>();
            using(var c=Database.Open())using(var cmd=new SQLiteCommand(@"SELECT p.Id,p.ExpenseCode,p.AmountRial,p.AllocationDriver,COALESCE(SUM(d.AmountRial),0),COALESCE(doc.DocumentNo,''),COALESCE(doc.Status,'')
FROM DailyOverheadPools p LEFT JOIN DailyOverheadDistributions d ON d.OverheadPoolId=p.Id
LEFT JOIN Documents doc ON doc.Id=p.ExpenseDocumentId
WHERE p.DailySheetId=@s GROUP BY p.Id ORDER BY p.Id",c))
            {cmd.Parameters.AddWithValue("@s",sheetId);using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(new WorkforceOverheadRow{Id=r.GetInt32(0),ExpenseCode=r.GetString(1),AmountRial=r.GetInt64(2),Driver=r.GetString(3),DistributedRial=r.GetInt64(4),DocumentNo=r.GetString(5),DocumentStatus=r.GetString(6)});}
            return rows;
        }

        public static WorkforceDailySummary GetSummary(int sheetId)
        {
            var s = new WorkforceDailySummary { SheetId=sheetId };
            using (var c = Database.Open())
            {
                using (var cmd = new SQLiteCommand("SELECT Status FROM WorkforceDailySheets WHERE Id=@s", c))
                { cmd.Parameters.AddWithValue("@s", sheetId); s.Status = Convert.ToString(cmd.ExecuteScalar()); }
                using (var cmd = new SQLiteCommand(@"SELECT COALESCE(SUM(CASE WHEN AttendanceType='INDIVIDUAL' THEN 1 ELSE 0 END),0),
COALESCE(SUM(CASE WHEN AttendanceType='AGGREGATE' THEN Headcount ELSE 0 END),0),
COALESCE(SUM(CASE WHEN Gender='MALE' THEN Headcount ELSE 0 END),0),
COALESCE(SUM(CASE WHEN Gender='FEMALE' THEN Headcount ELSE 0 END),0),
COALESCE(SUM(DurationMinutes),0),COALESCE(SUM(OvertimeMinutes),0)
FROM DailyAttendance WHERE DailySheetId=@s", c))
                {
                    cmd.Parameters.AddWithValue("@s", sheetId);
                    using (var r = cmd.ExecuteReader()) if (r.Read()) {
                        s.IndividualCount=r.GetInt32(0); s.AggregateCount=r.GetInt32(1); s.MaleCount=r.GetInt32(2);
                        s.FemaleCount=r.GetInt32(3); s.DurationMinutes=r.GetInt32(4); s.OvertimeMinutes=r.GetInt32(5);
                    }
                }
                using (var cmd = new SQLiteCommand("SELECT AllocatedKg FROM DailyWorkAllocations WHERE DailySheetId=@s", c))
                { cmd.Parameters.AddWithValue("@s", sheetId); using(var r=cmd.ExecuteReader()) while(r.Read())
                    s.AllocatedKg += decimal.Parse(Convert.ToString(r.GetValue(0),CultureInfo.InvariantCulture),CultureInfo.InvariantCulture); }
                using (var cmd = new SQLiteCommand("SELECT COALESCE(SUM(AmountRial),0) FROM DailyOverheadPools WHERE DailySheetId=@s", c))
                { cmd.Parameters.AddWithValue("@s", sheetId); s.OverheadRial=Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture); }
            }
            return s;
        }

        public static void LockDay(int sheetId, string reason)
        {
            if (!Session.IsAdministrator && Session.Role != "MANAGER") throw new UnauthorizedAccessException("فقط مدیر می‌تواند روز کاری را قفل کند.");
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                EnsureSheetEditable(c, tx, sheetId);
                using (var cmd = new SQLiteCommand(@"UPDATE WorkforceDailySheets SET Status='LOCKED',LockedAt=@t,LockedBy=@u,UnlockReason=NULL,Version=Version+1,UpdatedAt=@t,UpdatedBy=@u WHERE Id=@s", c, tx))
                {
                    cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmd.Parameters.AddWithValue("@u", Session.UserId); cmd.Parameters.AddWithValue("@s", sheetId); cmd.ExecuteNonQuery();
                }
                Audit(c, tx, "WORKFORCE_DAY_LOCK", "WorkforceDailySheets", sheetId, reason ?? "");
                tx.Commit();
            }
        }

        public static void ReopenDay(int sheetId,string reason)
        {
            if(!Session.IsAdministrator&&Session.Role!="MANAGER")throw new UnauthorizedAccessException("فقط مدیر می‌تواند روز قفل‌شده را بازگشایی کند.");
            if(string.IsNullOrWhiteSpace(reason))throw new ArgumentException("علت بازگشایی الزامی است.");
            using(var c=Database.Open())using(var tx=c.BeginTransaction())
            {
                using(var cmd=new SQLiteCommand("UPDATE WorkforceDailySheets SET Status='OPEN',LockedAt=NULL,LockedBy=NULL,UnlockReason=@reason,Version=Version+1,UpdatedAt=@at,UpdatedBy=@user WHERE Id=@id AND Status='LOCKED'",c,tx))
                {cmd.Parameters.AddWithValue("@reason",reason.Trim());cmd.Parameters.AddWithValue("@at",DateTime.Now.ToString("o",CultureInfo.InvariantCulture));cmd.Parameters.AddWithValue("@user",Session.UserId);cmd.Parameters.AddWithValue("@id",sheetId);if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("روز قفل‌شده پیدا نشد.");}
                Audit(c,tx,"WORKFORCE_DAY_REOPEN","WorkforceDailySheets",sheetId,reason.Trim());tx.Commit();
            }
        }

        private static void EnsureSheetEditable(SQLiteConnection c, SQLiteTransaction tx, int sheetId)
        {
            using (var cmd = new SQLiteCommand("SELECT Status FROM WorkforceDailySheets WHERE Id=@s", c, tx))
            {
                cmd.Parameters.AddWithValue("@s", sheetId);
                string status = Convert.ToString(cmd.ExecuteScalar());
                if (status == null) throw new InvalidOperationException("روز کاری پیدا نشد.");
                if (status == "LOCKED") throw new InvalidOperationException("روز کاری قفل است؛ برای اصلاح باید مدیر آن را با علت بازگشایی کند.");
            }
        }

        private static void EnsureDefaultGroups()
        {
            string[,] groups = {
                {"WG-RECEIVING","دریافت و تخلیه","RECEIVING"},
                {"WG-WAREHOUSE","انبار داخلی","WAREHOUSE"},
                {"WG-SORTING","خط سورتینگ","SORTING"},
                {"WG-PACKAGING","بسته‌بندی","PACKAGING"},
                {"WG-FIXED","کارکنان ثابت و اداری","FIXED_ADMIN"},
                {"WG-TRANSPORT","حمل‌ونقل","TRANSPORT"}
            };
            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                for (int i=0;i<groups.GetLength(0);i++)
                    using (var cmd = new SQLiteCommand(@"INSERT OR IGNORE INTO WorkGroups(Code,Title,WorkGroupType,IsActive,CreatedAt)
VALUES(@c,@t,@type,1,@at)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@c", groups[i,0]); cmd.Parameters.AddWithValue("@t", groups[i,1]);
                        cmd.Parameters.AddWithValue("@type", groups[i,2]); cmd.Parameters.AddWithValue("@at", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                        cmd.ExecuteNonQuery();
                    }
                tx.Commit();
            }
        }

        private static void Audit(SQLiteConnection c, SQLiteTransaction tx, string action, string entity, int id, string detail)
        {
            using (var cmd = new SQLiteCommand(@"INSERT INTO AuditEvents(ActorUserId,Action,EntityType,EntityId,EventAt,Details)
VALUES(@u,@a,@e,@id,@t,@d)", c, tx))
            {
                cmd.Parameters.AddWithValue("@u", Session.UserId); cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@e", entity); cmd.Parameters.AddWithValue("@id", id.ToString(CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("o", CultureInfo.InvariantCulture)); cmd.Parameters.AddWithValue("@d", detail ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}